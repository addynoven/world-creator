using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WorldCreator.Explore
{
    /// <summary>
    /// Third person on whatever ground it is given. Colliders are made from the ground's own meshes on
    /// the way in and removed on the way out, so drawing pays nothing for them.
    /// </summary>
    public sealed class Explorer : MonoBehaviour
    {
        private const float Height = 0.6f;
        private const float Crouch = 0.14f;

        /// <summary>The help line while walking.</summary>
        public const string Help = "WASD move   ·   Space jumps, Shift+Space high   ·   " +
                                   "Space again or F flies (Space up, C down, Shift fast)   ·   Tab draws   ·   H hide";

        private readonly List<MeshCollider> colliders = new List<MeshCollider>();
        private Camera view;
        private CharacterController body;
        private Figure figure;
        private Vector3 safe;
        private float lowest, speedY, facing, yaw, pitch = 18f, lift, back = 3.2f, grounding, fade, oldNear;
        private bool returning, settling;
        private Pilot pilot;
        private Vector3 flight, centre;
        private float radius, ceiling, floor, crouching, bob;
        private Texture2D veil;

        public Vector3 Position => body.transform.position;
        public bool Grounded => body.isGrounded;
        public bool Flying => pilot.Flying;
        public float Pitch => pitch;
        public int Returns { get; private set; }

        /// <summary>Drop in under the pointer. Returns null if there is nothing to stand on.</summary>
        public static Explorer Enter(Camera view, Vector2 pointer, IEnumerable<MeshFilter> ground)
        {
            var explorer = new GameObject("Explorer").AddComponent<Explorer>();
            explorer.view = view;
            if (explorer.Begin(pointer, ground)) return explorer;
            explorer.Leave();
            return null;
        }

        private bool Begin(Vector2 pointer, IEnumerable<MeshFilter> ground)
        {
            lowest = float.MaxValue;
            Bounds all = default;
            foreach (MeshFilter chunk in ground)
            {
                var collider = chunk.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = chunk.sharedMesh;
                colliders.Add(collider);
                lowest = Mathf.Min(lowest, collider.bounds.min.y);
                if (colliders.Count == 1) all = collider.bounds;
                else all.Encapsulate(collider.bounds);
            }
            // The space to fly in: well around and above the ground, and a way below it.
            centre = all.center;
            radius = new Vector2(all.extents.x, all.extents.z).magnitude + 30f;
            ceiling = all.max.y + 25f;
            floor = all.min.y - 14f;
            Physics.SyncTransforms();
            if (colliders.Count == 0 || !Landing(pointer, out Vector3 spot)) return false;

            var go = new GameObject("Walker");
            go.transform.SetParent(transform, false);
            go.transform.position = spot + Vector3.up * 0.6f; // a little drop in
            body = go.AddComponent<CharacterController>();
            body.height = Height;
            body.radius = 0.12f;
            body.center = new Vector3(0, Height / 2, 0);
            body.stepOffset = 0.19f; // stair steps rise 0.143
            body.skinWidth = 0.015f;
            body.slopeLimit = 55f;
            body.minMoveDistance = 0f;
            figure = new Figure(go.transform);
            safe = spot;
            yaw = facing = OpenSide(spot + Vector3.up * 0.6f, view.transform.eulerAngles.y);
            oldNear = view.nearClipPlane;
            view.nearClipPlane = 0.08f;
            veil = new Texture2D(1, 1);
            veil.SetPixel(0, 0, new Color(0.78f, 0.62f, 0.68f));
            veil.Apply();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Follow(1f);
            return true;
        }

        /// <summary>The direction, closest to the one we came from, with open space behind for the camera.</summary>
        private float OpenSide(Vector3 head, float from)
        {
            float chosen = from, best = 0f;
            for (int step = 0; step < 8; step++)
            {
                // 0, +45, -45, +90, -90 ...
                float turned = from + (step + 1) / 2 * 45f * (step % 2 == 0 ? -1f : 1f);
                float room = Room(head, Quaternion.Euler(pitch, turned, 0), back);
                if (room > best + 0.3f)
                {
                    best = room;
                    chosen = turned;
                }
            }
            return chosen;
        }

        private bool Landing(Vector2 pointer, out Vector3 spot)
        {
            if (Physics.Raycast(view.ScreenPointToRay(pointer), out RaycastHit hit, 500f))
            {
                if (hit.normal.y > 0.6f)
                {
                    spot = hit.point;
                    return true;
                }
                // A wall: stand on whatever is on top of it.
                return Surface(hit.point - hit.normal * 0.2f, out spot);
            }
            // Missed: the piece of ground nearest to the pointer on screen.
            float best = float.MaxValue;
            Vector3 near = colliders[0].bounds.center;
            foreach (MeshCollider piece in colliders)
            {
                Vector3 on = view.WorldToScreenPoint(piece.bounds.center);
                float distance = ((Vector2)on - pointer).sqrMagnitude;
                if (on.z > 0 && distance < best)
                {
                    best = distance;
                    near = piece.bounds.center;
                }
            }
            // The centre may hang over a gap, so look around it too.
            for (int ring = 0; ring <= 6; ring++)
            for (int turn = 0; turn < 8; turn++)
                if (Surface(near + Quaternion.Euler(0, turn * 45f, 0) * Vector3.forward * ring, out spot))
                    return true;
            spot = default;
            return false;
        }

        /// <summary>The highest thing to stand on above or below a point.</summary>
        private static bool Surface(Vector3 at, out Vector3 spot)
        {
            bool found = Physics.Raycast(new Vector3(at.x, 100f, at.z), Vector3.down, out RaycastHit hit, 200f);
            spot = hit.point;
            return found;
        }

        public void Leave()
        {
            foreach (MeshCollider collider in colliders)
                if (collider != null)
                    Destroy(collider);
            colliders.Clear();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (body != null) view.nearClipPlane = oldNear;
            Destroy(gameObject);
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (body == null || keys == null) return;
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);

            if (mouse != null)
            {
                Vector2 look = mouse.delta.ReadValue();
                yaw += look.x * 0.14f;
                pitch -= look.y * 0.12f;
                pitch = pilot.Flying
                    ? Mathf.Clamp(pitch, -80f, 80f)
                    // Coming out of flight the view swings back gently instead of snapping.
                    : Mathf.Clamp(pitch, Mathf.Min(-35f, pitch + 120f * dt), Mathf.Max(75f, pitch - 120f * dt));
            }

            var stick = new Vector2(
                Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed),
                Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed));
            bool space = keys.spaceKey.isPressed;
            bool shift = keys.shiftKey.isPressed;

            // Just put back: stand still until the keys are let go, or a held one walks you off again.
            settling &= stick != Vector2.zero || space;
            if (settling)
            {
                stick = Vector2.zero;
                pilot.SpaceReady = false;
                space = true;
            }

            bool grounded = body.isGrounded;
            bool wasFlying = pilot.Flying;
            Jump jump = Motion.Step(ref pilot, grounded, space, keys.spaceKey.wasPressedThisFrame && !settling, shift,
                keys.fKey.wasPressedThisFrame && !settling, dt);

            Vector3 move = Quaternion.Euler(0, yaw, 0) * new Vector3(stick.x, 0, stick.y).normalized;
            if (pilot.Flying)
            {
                if (!wasFlying)
                {
                    flight = move * Motion.WalkSpeed + Vector3.up * (grounded ? Motion.TakeOff : speedY);
                    crouching = 0f;
                }
                flight = Motion.Fly(flight, stick, yaw, pitch, space && pilot.SpaceReady,
                    keys.cKey.isPressed || keys.leftCtrlKey.isPressed, shift, dt);
                flight = Motion.Limit(flight, Position, centre, radius, floor, ceiling);
            }
            else
            {
                if (wasFlying) speedY = grounded ? 0f : flight.y; // from here it is an ordinary fall
                if (jump == Jump.Super && crouching <= 0f) crouching = Crouch;
                else if (jump == Jump.Normal && crouching <= 0f) speedY = Motion.JumpSpeed;
                else if (crouching > 0f && (crouching -= dt) <= 0f)
                {
                    speedY = Motion.SuperJumpSpeed;
                    pilot.Jumped = true; // a press right after take-off flies, it does not jump again
                }
                else speedY = Motion.Vertical(speedY, grounded, dt);
            }

            Vector3 before = Position;
            CollisionFlags hit = body.Move((pilot.Flying ? flight : move * Motion.WalkSpeed + Vector3.up * speedY) * dt);
            Vector3 walked = Position - before;
            walked.y = 0;
            if ((hit & CollisionFlags.Above) != 0)
            {
                speedY = Mathf.Min(speedY, 0f);
                flight.y = Mathf.Min(flight.y, 0f);
            }

            if (move != Vector3.zero)
                facing = Mathf.MoveTowardsAngle(facing, Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg, 620f * dt);
            body.transform.rotation = Quaternion.Euler(0, facing, 0);

            // Squash before a high jump, stretch on the way up.
            float stretch = crouching > 0f ? -1f : pilot.Flying ? 0f : Mathf.InverseLerp(Motion.JumpSpeed, Motion.SuperJumpSpeed, speedY);
            bob += dt;
            float hover = pilot.Flying ? Mathf.Sin(bob * 2.2f) * 0.035f : 0f;
            figure.Animate(walked.magnitude, body.isGrounded, pilot.Flying, pilot.Flying ? flight.magnitude / Motion.FlyFast : 0f,
                stretch, hover, dt);

            Remember(dt);
            ComeBack(dt);
            Follow(dt);
        }

        private static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);

        /// <summary>Only places with ground all around count, so you are not put back on an edge.</summary>
        private void Remember(float dt)
        {
            grounding = body.isGrounded ? grounding + dt : 0f;
            if (grounding < 0.35f) return;
            for (int i = 0; i < 4; i++)
            {
                Vector3 probe = Position + Quaternion.Euler(0, i * 90f, 0) * Vector3.forward * 0.45f;
                if (!Physics.Raycast(probe + Vector3.up * 0.3f, Vector3.down, 0.8f)) return;
            }
            safe = Position;
        }

        /// <summary>Fallen off: the view clouds over, you are put back, it clears.</summary>
        private void ComeBack(float dt)
        {
            if (pilot.Flying) returning = false; // flying may go below; only a fall is brought back
            else if (Position.y < lowest - 4f) returning = true;
            fade = Mathf.MoveTowards(fade, returning ? 1f : 0f, dt * 2f);
            if (!returning || fade < 1f) return;
            body.enabled = false;
            body.transform.position = safe + Vector3.up * 0.3f;
            body.enabled = true;
            speedY = 0f;
            flight = Vector3.zero;
            crouching = 0f;
            pilot = default;
            returning = false;
            settling = true;
            Returns++;
            Follow(1f);
        }

        private void Follow(float dt)
        {
            Vector3 head = Position + Vector3.up * 0.6f;
            // A wall behind? Rise and look down from above instead of pressing into the walker's hat.
            float wanted = 0f, best = -1f;
            back = dt >= 1f ? 3.2f : Mathf.MoveTowards(back, pilot.Flying ? 4.4f : 3.2f, 1.6f * dt);
            // In flight the view is where you steer, so it is never tipped for you.
            for (int step = 0; step <= (pilot.Flying ? 0 : 4); step++)
            {
                float room = Room(head, Quaternion.Euler(Mathf.Min(pitch + step * 10f, Mathf.Max(pitch, 52f)), yaw, 0), back);
                if (room > best + 0.1f)
                {
                    best = room;
                    wanted = step * 10f;
                }
                if (room >= 1.6f) break;
            }
            lift = dt >= 1f ? wanted : Mathf.Lerp(lift, wanted, 1f - Mathf.Exp(-6f * dt));
            Quaternion look = Quaternion.Euler(Mathf.Min(pitch + lift, Mathf.Max(pitch, 52f)), yaw, 0);
            Vector3 goal = head + look * Vector3.back * Room(head, look, back);
            float ease = dt >= 1f ? 1f : 1f - Mathf.Exp(-20f * dt);
            view.transform.SetPositionAndRotation(Vector3.Lerp(view.transform.position, goal, ease), look);
        }

        /// <summary>How far back the camera can sit. The walker's own collider is skipped: the cast starts inside it.</summary>
        private static float Room(Vector3 head, Quaternion look, float distance)
        {
            return Physics.SphereCast(head, 0.12f, look * Vector3.back, out RaycastHit wall, distance)
                ? Mathf.Max(0.6f, wall.distance)
                : distance;
        }

        private void OnGUI()
        {
            if (fade <= 0f) return;
            GUI.color = new Color(1, 1, 1, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), veil);
            GUI.color = Color.white;
        }
    }
}
