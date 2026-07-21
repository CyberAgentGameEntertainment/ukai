// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using TestHelper.Attributes;
using TestHelper.UI;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace Ukai.Components
{
    [TestFixture]
    [Category("Integration")]
    public class RabbitTest
    {
        private static readonly GameObjectFinder s_finder = new();
        private const string TestScene = "../../Scenes/MoveOnFieldTest.unity";
        private GameObject _capsule;

        [SetUp]
        public async Task SetUp()
        {
            await Awaitable.NextFrameAsync();

            var result = await s_finder.FindByNameAsync("Capsule", reachable: false);
            _capsule = result.GameObject;
        }

        private static IEnumerable<TestCaseData> s_calcAxisTestCases = new TestCaseData[]
        {
            new(new Vector3(0, 1, 5), new Vector3(0, 1, 1f)) { TestName = "Forward" },
            new(new Vector3(0, 1, -5), new Vector3(0, 1, -1f)) { TestName = "Back" },
            new(new Vector3(5, 1, 0), new Vector3(1f, 1, 0)) { TestName = "Right" },
            new(new Vector3(-5, 1, 0), new Vector3(-1f, 1, 0)) { TestName = "Left" }
        };

        [TestCaseSource(nameof(s_calcAxisTestCases))]
        [LoadScene(TestScene)]
        public void ResetPosition_SetOutOfColliderPosition(Vector3 dst, Vector3 expected)
        {
            Assume.That(_capsule.transform.position, Is.EqualTo(new Vector3(0, 1, 0)));
            Assume.That(_capsule.GetComponent<CapsuleCollider>().radius, Is.EqualTo(0.5f));

            var rabbitObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Assume.That(rabbitObject.GetComponent<SphereCollider>().radius, Is.EqualTo(0.5f));

            var sut = rabbitObject.AddComponent<Rabbit>();
            sut.ResetPosition(_capsule, dst);

            Assert.That(sut.transform.position, Is.EqualTo(expected)
                .Using(new Vector3EqualityComparer(0.001f)));
        }
    }
}
