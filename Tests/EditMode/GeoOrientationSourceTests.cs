using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SceneGeography.Tests
{
    public sealed class GeoOrientationSourceTests
    {
        [System.Serializable]
        sealed class LegacyOrientationData
        {
            public GeoOrientationKind kind;
            public bool useTransformTarget;
        }

        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(1, true)]
        [TestCase(3, true)]
        public void LegacySerializedSourcesMigrateWithoutAnOverrideSelector(int oldKind, bool tracked)
        {
            var host = new GameObject("Legacy orientation");
            try
            {
                var orientation = host.AddComponent<GeoOrientation>();
                EditorUtility.CopySerializedManagedFieldsOnly(new LegacyOrientationData
                {
                    kind = (GeoOrientationKind)oldKind,
                    useTransformTarget = tracked
                }, orientation);
                Assert.That(orientation.source, Is.EqualTo(tracked ? GeoOrientationSource.TransformTarget : (GeoOrientationSource)oldKind));
                var serialized = new SerializedObject(orientation);
                Assert.That(serialized.FindProperty("useTransformTarget").boolValue, Is.False);
                orientation.source = GeoOrientationSource.WorldTarget;
                EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(orientation), orientation);
                Assert.That(orientation.source, Is.EqualTo(GeoOrientationSource.WorldTarget));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void NumericRequestsRemainSceneIndependentAndSelectTheComponentSource()
        {
            var host = new GameObject("Orientation source");
            var target = new GameObject("Tracked target");
            try
            {
                var orientation = host.AddComponent<GeoOrientation>();
                orientation.SetTransformTarget(target.transform, GeoLookMode.Full3D);
                Assert.That(orientation.source, Is.EqualTo(GeoOrientationSource.TransformTarget));
                orientation.SetRequest(GeoOrientationRequest.ForHeading(GeoHeading.FromDegrees(45)));
                Assert.That(orientation.source, Is.EqualTo(GeoOrientationSource.Heading));
                Assert.That(orientation.transformTarget, Is.Null);
                orientation.SetRequest(GeoOrientationRequest.ForWorldTarget(Vector3.forward, GeoLookMode.Horizontal));
                Assert.That(orientation.source, Is.EqualTo(GeoOrientationSource.WorldTarget));
                orientation.SetRequest(GeoOrientationRequest.ForGeoTarget(GeoTestData.Origin.ToCoordinate(), GeoLookMode.Full3D));
                Assert.That(orientation.source, Is.EqualTo(GeoOrientationSource.GeoTarget));
                Assert.That(System.Enum.GetValues(typeof(GeoOrientationKind)).Length, Is.EqualTo(4));
                Assert.That(System.Enum.GetValues(typeof(GeoOrientationSource)).Length, Is.EqualTo(4));
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(target);
            }
        }
    }
}
