using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using WorldCreator.Clay;
using WorldCreator.Core;
using WorldCreator.Explore;
using WorldCreator.Scenery;
using WorldCreator.Sound;
using WorldCreator.Town;

namespace WorldCreator.Studio
{
    /// <summary>Wires pointer to clay to town to picture.</summary>
    public sealed class StudioScreen : MonoBehaviour
    {
        /// <summary>While dragging, rebuild at most this often.</summary>
        private const float RebuildEvery = 0.08f;

        public ClayField Clay { get; private set; }
        public OrbitCamera Orbit { get; private set; }
        public TownView View { get; private set; }
        public int Seed { get; private set; } = 9;
        public bool Erasing { get; private set; }
        public bool HelpShown { get; private set; } = true;
        public int PartCount { get; private set; }
        public int HouseCount { get; private set; }
        public float LastRebuildMs { get; private set; }

        public Soundscape Sound { get; private set; }
        private TownSounds townSounds;
        private Birds birds;
        /// <summary>The town as it stands.</summary>
        public IReadOnlyList<Part> Parts { get; private set; } = new List<Part>();
        /// <summary>Around all the houses; null while there are none.</summary>
        public Bounds? TownBounds { get; private set; }

        /// <summary>Set while walking about; null while drawing.</summary>
        public Explorer Walker { get; private set; }

        /// <summary>Where the walker was when Tab was last pressed.</summary>
        private Spot? left;
        private bool stale;
        private float lastRebuild;
        private Brush brush;
        private Ground ground;
        /// <summary>The town's parts, kept up to date tile by tile.</summary>
        public TownBuilder Builder { get; } = new TownBuilder();
        /// <summary>A script holds the brush: the mouse and keys are left alone.</summary>
        public bool Scripted;
        /// <summary>The town stands on the land (G), or floats.</summary>
        public bool OnGround { get; private set; } = true;
        private GUIStyle help;
        /// <summary>The file the town is kept in.</summary>
        private string keep;
        private bool unsaved;

        public static StudioScreen Open() => new GameObject("Studio").AddComponent<StudioScreen>();

        private void Awake()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                camera.gameObject.AddComponent<AudioListener>();
            }
            Atmosphere.Build(camera);
            Clay = new ClayField();
            View = new TownView();
            Orbit = new OrbitCamera(camera);
            ground = new Ground();
            brush = new Brush(this);
            keep = SaveFile();
            Load();
            bool own = Environment.GetCommandLineArgs() is string[] args &&
                       (Array.IndexOf(args, "-film") >= 0 || Array.IndexOf(args, "-benchmark") >= 0);
            Sound = Soundscape.Open(!own, own ? 9 : 0);
            townSounds = new TownSounds(Sound);
            townSounds.Changed(Parts, true);
            birds = new Birds();
            birds.Around(TownBounds);
        }

        /// <summary>Film and benchmark runs, and the Editor, have their own: never the player's.</summary>
        private static string SaveFile()
        {
            string[] args = Environment.GetCommandLineArgs();
            foreach (string run in new[] { "-film", "-benchmark" })
            {
                int at = Array.IndexOf(args, run);
                if (at < 0 || at + 1 >= args.Length) continue;
                string own = args[at + 1] + ".town";
                File.Delete(own);
                return own;
            }
            return Path.Combine(Application.persistentDataPath, Application.isEditor ? "editor-town.txt" : "town.txt");
        }

        private void Load()
        {
            Save save = Save.FromFile(keep);
            if (save == null) return;
            Seed = save.Seed;
            SetGround(save.Ground);
            Clay.Load(save.Strokes);
            if (save.Spot is SavedSpot at)
                left = new Spot
                {
                    Position = new Vector3(at.X, at.Y, at.Z), Yaw = at.Yaw, Pitch = at.Pitch, Facing = at.Facing,
                    Flying = at.Flying
                };
            Rebuild();
            unsaved = false;
        }

        private void SetGround(bool on)
        {
            OnGround = on;
            ground.Shown = on;
            stale = true;
        }

        /// <summary>The clay changed: build again soon.</summary>
        public void Changed() => stale = true;

        private void Keep()
        {
            unsaved = false;
            Spot? at = Walker != null ? Walker.Here : left;
            var save = new Save { Seed = Seed, Ground = OnGround, Strokes = Clay.Strokes() };
            if (at is Spot s)
                save.Spot = new SavedSpot
                {
                    X = s.Position.x, Y = s.Position.y, Z = s.Position.z, Yaw = s.Yaw, Pitch = s.Pitch,
                    Facing = s.Facing, Flying = s.Flying
                };
            try
            {
                save.ToFile(keep);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("The town could not be saved: " + e.Message);
            }
        }

        private void OnApplicationQuit() => Keep();

        private void Start()
        {
            Benchmark.StartIfAsked(this);
            Film.StartIfAsked(this);
        }

        private void Update()
        {
            birds.Tick(Time.deltaTime);
            townSounds.Tick(Orbit.Camera.transform.position, Walker != null);
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (Scripted)
            {
                keys = null;
                mouse = null;
            }
            if (Walker != null)
            {
                if (keys != null && keys.hKey.wasPressedThisFrame) HelpShown = !HelpShown;
                if (keys != null && keys.tabKey.wasPressedThisFrame) BackToDrawing();
                View.Tick();
                if (Walker != null)
                    Sound.Move(Walker.Speed, Walker.Height01, Walker.Flying, Walker.Stepped);
                return;
            }
            if (keys != null) ReadKeys(keys);
            if (mouse != null) ReadMouse(mouse, keys);
            Orbit.Tick(Time.unscaledDeltaTime);
            if (stale && (!Clay.IsStroking || Time.unscaledTime - lastRebuild >= RebuildEvery)) Rebuild();
            View.Tick();
            Sound.Move(0f, 0f, false, 0f);
            if (unsaved && !stale && !Clay.IsStroking) Keep();
        }

        private void ReadKeys(Keyboard keys)
        {
            bool ctrl = keys.ctrlKey.isPressed;
            if (ctrl && keys.zKey.wasPressedThisFrame) stale |= Clay.Undo();
            if (ctrl && keys.yKey.wasPressedThisFrame) stale |= Clay.Redo();
            if (ctrl) return;
            if (keys.spaceKey.wasPressedThisFrame) DropIn(keys.shiftKey.isPressed);
            if (keys.eKey.wasPressedThisFrame) Erasing = !Erasing;
            if (keys.hKey.wasPressedThisFrame) HelpShown = !HelpShown;
            if (keys.gKey.wasPressedThisFrame) SetGround(!OnGround);
            if (keys.leftBracketKey.wasPressedThisFrame) brush.Resize(-1);
            if (keys.rightBracketKey.wasPressedThisFrame) brush.Resize(1);
            if (keys.rKey.wasPressedThisFrame)
            {
                Seed = UnityEngine.Random.Range(0, 16384);
                stale = true;
            }
        }

        /// <param name="anew">Start under the pointer instead of where you left.</param>
        public void DropIn(bool anew)
        {
            Clay.End();
            if (stale) Rebuild();
            Vector2 pointer = Mouse.current != null
                ? Mouse.current.position.ReadValue()
                : new Vector2(Screen.width / 2f, Screen.height / 2f);
            brush.Hide();
            Walker = Explorer.Enter(Orbit.Camera, pointer, Walkable(), anew ? null : left);
        }

        /// <summary>Drop in at a chosen place (the film does).</summary>
        public void DropAt(Spot at)
        {
            left = at;
            DropIn(false);
        }

        public void BackToDrawing()
        {
            if (Walker == null) return;
            left = Walker.Here;
            Walker.Leave();
            Walker = null;
            Keep();
        }

        private IEnumerable<MeshFilter> Walkable()
        {
            foreach (MeshFilter chunk in View.Chunks) yield return chunk;
            if (OnGround) yield return ground.Land;
        }

        private void ReadMouse(Mouse mouse, Keyboard keys)
        {
            Vector2 at = mouse.position.ReadValue();
            Vector2 moved = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed) Orbit.Turn(moved);
            if (mouse.middleButton.isPressed) Orbit.Pan(moved);
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f) Orbit.Zoom(Mathf.Sign(wheel));

            if (mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed) brush.Press(at, Erasing);
            else if (mouse.leftButton.isPressed && Clay.IsStroking)
                brush.Drag(at, keys != null && keys.shiftKey.isPressed, keys != null && keys.altKey.isPressed);
            if (!mouse.leftButton.isPressed && Clay.IsStroking) brush.Release();
            if (mouse.rightButton.isPressed || mouse.middleButton.isPressed) brush.Hide();
            else brush.Show(at, Erasing);
        }

        public void Rebuild()
        {
            float started = Time.realtimeSinceStartup;
            var parts = Builder.Update(Clay, Seed, OnGround, Clay.TakeDirty());
            View.Show(parts);
            ground.Clear(OnGround ? Builder.Solid : (Func<int, int, int, bool>)null);
            Parts = parts;
            PartCount = parts.Count;
            HouseCount = 0;
            Bounds? around = null;
            var origin = new Vector3(Config.OriginX, Config.OriginY, Config.OriginZ);
            foreach (Part part in parts)
                if (part.Kind == PartKind.Wall)
                {
                    HouseCount++;
                    Prim p = part.Prims[0];
                    var house = new Bounds(origin + new Vector3(p.X, p.Y, p.Z), new Vector3(p.Sx, p.Sy, p.Sz));
                    if (around is Bounds all)
                    {
                        all.Encapsulate(house);
                        around = all;
                    }
                    else around = house;
                }
            TownBounds = around;
            // Not there yet while the saved town is being loaded.
            townSounds?.Changed(parts, false);
            birds?.Around(around);
            LastRebuildMs = (Time.realtimeSinceStartup - started) * 1000f;
            lastRebuild = Time.unscaledTime;
            stale = false;
            unsaved = true;
        }

        private void OnGUI()
        {
            if (!HelpShown) return;
            int size = Mathf.Max(12, Screen.height / 68);
            if (help == null || help.fontSize != size)
                help = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = size };
            string text = Walker != null
                ? Explorer.Help
                : (Erasing ? "erasing   ·   " : "") +
                  "drag builds on what you point at   ·   Shift pulls up   ·   Alt straight   ·   [ ] brush   ·   " +
                  "right-drag turns   ·   wheel zooms\nE erase   ·   G ground   ·   Ctrl+Z / Ctrl+Y undo, redo   ·   " +
                  "R new seed   ·   Space drops in or goes back, Shift+Space at the pointer   ·   M sound, - = volume   ·   H hide";
            var line = new Rect(0, Screen.height - size * 4f, Screen.width, size * 3.4f);
            help.normal.textColor = new Color(0.1f, 0.05f, 0.1f, 0.45f);
            GUI.Label(new Rect(line.x + 1, line.y + 1, line.width, line.height), text, help);
            help.normal.textColor = new Color(1f, 0.94f, 0.86f, 0.75f);
            GUI.Label(line, text, help);
        }
    }
}
