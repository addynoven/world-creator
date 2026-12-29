using UnityEngine;
using WorldCreator.Scenery;
using WorldCreator.Town;

namespace WorldCreator.Explore
{
    /// <summary>A small walker: red coat, teal hat, yellow scarf that opens into wings in flight.</summary>
    internal sealed class Figure
    {
        public readonly Transform Root;
        private readonly Transform body, leftLeg, rightLeg, wings;
        private float stride, open, shape;

        public Figure(Transform parent)
        {
            Material material = PrimMesh.NewMaterial();
            Transform Piece(string name, Transform under, Vector3 at, params Prim[] prims)
            {
                var go = new GameObject(name);
                go.transform.SetParent(under, false);
                go.transform.localPosition = at;
                go.AddComponent<MeshFilter>().sharedMesh = PrimMesh.Make(prims);
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                return go.transform;
            }

            Root = new GameObject("Figure").transform;
            Root.SetParent(parent, false);
            body = Piece("Body", Root, Vector3.zero,
                new Prim(Shape.Cone, 0, 0.31f, 0, 0.28f, 0.34f, 0.24f, 0xc4442f),
                new Prim(Shape.Ball, 0, 0.47f, 0, 0.17f, 0.17f, 0.17f, 0xf2c9a0),
                new Prim(Shape.Cone, 0, 0.58f, 0, 0.22f, 0.13f, 0.22f, 0x2e6f75),
                new Prim(Shape.Box, 0, 0.39f, 0, 0.16f, 0.05f, 0.14f, 0xe39a2d),
                new Prim(Shape.Box, 0, 0.29f, -0.11f, 0.12f, 0.15f, 0.07f, 0x6e4331));
            leftLeg = Piece("Left leg", Root, new Vector3(-0.055f, 0.17f, 0),
                new Prim(Shape.Box, 0, -0.085f, 0, 0.065f, 0.17f, 0.075f, 0x3d3550));
            rightLeg = Piece("Right leg", Root, new Vector3(0.055f, 0.17f, 0),
                new Prim(Shape.Box, 0, -0.085f, 0, 0.065f, 0.17f, 0.075f, 0x3d3550));
            wings = Piece("Wings", Root, new Vector3(0, 0.4f, -0.05f),
                new Prim(Shape.Box, -0.24f, 0, -0.05f, 0.36f, 0.015f, 0.2f, 0xe39a2d, -0.25f),
                new Prim(Shape.Box, 0.24f, 0, -0.05f, 0.36f, 0.015f, 0.2f, 0xe39a2d, 0.25f));
            wings.localScale = Vector3.zero;
        }

        /// <param name="stretch">-1 crouching to jump, 0 normal, 1 shooting upwards.</param>
        /// <param name="speed">Flight speed, 0 to 1; the figure leans into it.</param>
        public void Animate(float walked, bool grounded, bool flying, float speed, float stretch, float hover, float dt)
        {
            stride += walked * 11f;
            bool walking = !flying && grounded && walked > 0.001f;
            float swing = walking ? Mathf.Sin(stride) * 38f : grounded ? 0f : flying ? 12f : 22f;
            leftLeg.localRotation = Quaternion.Euler(swing, 0, 0);
            rightLeg.localRotation = Quaternion.Euler(flying ? swing : -swing, 0, 0);
            body.localPosition = new Vector3(0, walking ? Mathf.Abs(Mathf.Cos(stride)) * 0.02f : 0, 0);
            open = Mathf.MoveTowards(open, flying ? 1f : 0f, dt * 5f);
            wings.localScale = Vector3.one * open;
            shape = Mathf.Lerp(shape, stretch, 1f - Mathf.Exp(-22f * dt));
            Root.localScale = new Vector3(1f - 0.14f * shape, 1f + 0.3f * shape, 1f - 0.14f * shape);
            Root.localPosition = new Vector3(0, hover, 0);
            Root.localRotation = Quaternion.Euler(open * (8f + 40f * speed), 0, 0);
        }
    }
}
