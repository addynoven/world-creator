using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using WorldCreator.Explore;

namespace WorldCreator.Tests
{
    /// <summary>The coming-back rule, on mesh colliders like the town's.</summary>
    public class ReturnTests
    {
        private readonly List<GameObject> made = new List<GameObject>();
        private Mesh cube;

        private void Block(Vector3 at, Vector3 size)
        {
            var go = new GameObject("Block");
            go.transform.position = at;
            go.transform.localScale = size;
            go.AddComponent<MeshCollider>().sharedMesh = cube;
            made.Add(go);
            Physics.SyncTransforms();
        }

        [SetUp]
        public void Floor()
        {
            var sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = sample.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(sample);
            Block(new Vector3(500, -0.5f, 0), new Vector3(10, 1, 10));
        }

        [TearDown]
        public void Clear()
        {
            foreach (GameObject go in made) Object.DestroyImmediate(go);
            made.Clear();
        }

        [Test]
        public void TheSameSpotIsExactlyTheSameSpot()
        {
            var left = new Vector3(501.234f, 0.0151f, 0.567f);
            Assert.IsTrue(Return.Find(left, false, out Vector3 spot));
            Assert.AreEqual(left.x, spot.x);
            Assert.AreEqual(left.y, spot.y);
            Assert.AreEqual(left.z, spot.z);
        }

        [Test]
        public void AFlightIsTakenUpInTheAirWhereItWas()
        {
            var left = new Vector3(520, 7, 3); // off the edge, high up
            Assert.IsTrue(Return.Find(left, true, out Vector3 spot));
            Assert.AreEqual(left, spot);
        }

        [Test]
        public void AHouseBuiltThereNeverHoldsYou()
        {
            Block(new Vector3(500, 2, 0), new Vector3(4, 4, 4));
            var left = new Vector3(501, 0.015f, 0);
            Assert.IsTrue(Return.Find(left, false, out Vector3 spot));
            Assert.IsTrue(Return.Stands(spot));
            bool inside = Mathf.Abs(spot.x - 500) < 2 && Mathf.Abs(spot.z) < 2 && spot.y < 3.9f;
            Assert.IsFalse(inside, $"put inside the house at {spot}");
            Assert.Less(Vector3.Distance(spot, left), 1.5f, "the near side, a step away");
        }

        [Test]
        public void AFlightSwallowedByAHouseComesOutOfIt()
        {
            Block(new Vector3(500, 5, 0), new Vector3(4, 4, 4));
            var left = new Vector3(500, 6.2f, 0);
            Assert.IsTrue(Return.Find(left, true, out Vector3 spot));
            Assert.IsTrue(Return.Free(spot));
            Assert.Greater(Mathf.Max(Mathf.Abs(spot.x - 500), Mathf.Abs(spot.z), Mathf.Abs(spot.y + 0.3f - 5)), 2f);
            Assert.Less(Vector3.Distance(spot, left), 1.4f);
        }

        [Test]
        public void GroundThatWentAwayGivesTheNearestGround()
        {
            var left = new Vector3(508, 0.015f, 0); // three past the edge
            Assert.IsTrue(Return.Find(left, false, out Vector3 spot));
            Assert.IsTrue(Return.Stands(spot));
            Assert.AreEqual(505f, spot.x, 0.3f);
        }
    }
}
