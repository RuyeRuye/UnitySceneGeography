using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SceneGeography.Tests
{
    public sealed class GeoLifecyclePlayModeTests
    {
        GameObject host, root, poi;
        GeoReference reference;
        GeoCalibrationProfile profile;
        [SetUp]
        public void SetUp()
        {
            host = new GameObject("Play reference");
            root = new GameObject("Play root");
            poi = new GameObject("Play POI");
            reference = host.AddComponent<GeoReference>();
            profile = ScriptableObject.CreateInstance<GeoCalibrationProfile>();
            GeoTestData.FillProfile(profile, GeoCalibrationMode.Upright);
            reference.TrySetRoot(root.transform, out _);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(poi);
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(profile);
        }

        [Test]
        public void ProfileInitializationPreservesBindingAndPreviousSolutionOnFailure()
        {
            Assert.That(reference.TryInitializeFromProfile(profile, out var report, out var error), Is.True, error.ToString());
            Assert.That(reference.ActiveProfile, Is.SameAs(profile));
            Assert.That(reference.AssignedProfile, Is.Null);
            long version = reference.CalibrationVersion;
            Assert.That(reference.TryInitializeFromProfile(null, out var failed, out error), Is.False);
            Assert.That(failed, Is.Null);
            Assert.That(error.Code, Is.EqualTo(GeoErrorCode.InvalidConfiguration));
            Assert.That(reference.CurrentReport, Is.SameAs(report));
            Assert.That(reference.CalibrationVersion, Is.EqualTo(version));
            Assert.That(reference.ActiveProfile, Is.SameAs(profile));
            Initialize();
            Assert.That(reference.ActiveProfile, Is.Null);
            Assert.That(reference.TryInitializeFromProfile(profile, out _, out _), Is.True);
            reference.Clear();
            Assert.That(reference.ActiveProfile, Is.Null);
        }

        void Initialize()
        {
            Assert.That(profile.TryBuildRequest(out var request, out var error), Is.True, error.ToString());
            Assert.That(reference.TryInitialize(request, out _, out error), Is.True, error.ToString());
        }

        [UnityTest]
        public IEnumerator UnifiedOrientationSourceTracksAndSwitchesWithoutFallback()
        {
            Initialize();
            var target = new GameObject("Orientation tracking target");
            try
            {
                var orientation = poi.AddComponent<GeoOrientation>();
                orientation.Configure(reference, GeoOrientationRequest.ForHeading(GeoHeading.FromDegrees(0)), Quaternion.identity);
                target.transform.position = new Vector3(10, 0, 20);
                orientation.SetTransformTarget(target.transform, GeoLookMode.Full3D);
                Assert.That(orientation.TryApply(out var error), Is.True, error.ToString());
                Assert.That(orientation.source, Is.EqualTo(GeoOrientationSource.TransformTarget));
                target.transform.position = new Vector3(-20, 0, 10);
                yield return null;
                yield return null;
                Assert.That(Vector3.Dot(poi.transform.forward, target.transform.position.normalized), Is.GreaterThan(.999));
                var previous = poi.transform.rotation;
                Object.DestroyImmediate(target);
                yield return null;
                yield return null;
                Assert.That(orientation.LastError.Code, Is.EqualTo(GeoErrorCode.MissingLookTarget));
                Assert.That(Quaternion.Angle(previous, poi.transform.rotation), Is.LessThan(.01));
                orientation.SetRequest(GeoOrientationRequest.ForHeading(GeoHeading.FromDegrees(90)));
                Assert.That(orientation.TryApply(out error), Is.True, error.ToString());
                Assert.That(orientation.source, Is.EqualTo(GeoOrientationSource.Heading));
                reference.TryGetWorldAxes(out var axes, out _);
                Assert.That(Vector3.Dot(poi.transform.forward, axes.East), Is.GreaterThan(.999));
            }
            finally
            {
                if (target != null)
                {
                    Object.DestroyImmediate(target);
                }
            }
        }

        [UnityTest]
        public IEnumerator AnchorWaitsForInitializationThenFollowsRoot()
        {
            var anchor = poi.AddComponent<GeoAnchor>();
            anchor.Configure(reference, new GeoPlacement(GeoTestData.Origin.ToCoordinate()));
            yield return null;
            Assert.That(anchor.HasAppliedPosition, Is.False);
            Initialize();
            Assert.That(anchor.HasAppliedPosition, Is.True);
            var before = poi.transform.position;
            root.transform.position += Vector3.right * 10;
            yield return null;
            yield return null;
            Assert.That(poi.transform.position.x - before.x, Is.EqualTo(10).Within(.001));
            root.transform.localScale = new Vector3(1, 2, 1);
            before = poi.transform.position;
            yield return null;
            yield return null;
            Assert.That(poi.transform.position, Is.EqualTo(before));
            Assert.That(anchor.LastError.Code, Is.EqualTo(GeoErrorCode.InvalidRootTransform));
            root.transform.localScale = Vector3.one;
            yield return null;
            yield return null;
            Assert.That(anchor.LastError.IsNone, Is.True);
        }

        [UnityTest]
        public IEnumerator DisabledBindingDoesNotCompeteWithMovement()
        {
            var anchor = poi.AddComponent<GeoAnchor>();
            anchor.Configure(reference, new GeoPlacement(GeoTestData.Origin.ToCoordinate()));
            Initialize();
            anchor.enabled = false;
            poi.transform.position = new Vector3(1, 2, 3);
            root.transform.position += Vector3.right * 20;
            yield return null;
            yield return null;
            Assert.That(poi.transform.position, Is.EqualTo(new Vector3(1, 2, 3)));
            anchor.enabled = true;
            yield return null;
            yield return null;
            Assert.That(poi.transform.position, Is.Not.EqualTo(new Vector3(1, 2, 3)));
        }

        [UnityTest]
        public IEnumerator DestroyedLookTargetKeepsLastRotation()
        {
            Initialize();
            var target = new GameObject("Look target");
            target.transform.position = Vector3.forward * 30;
            var orientation = poi.AddComponent<GeoOrientation>();
            orientation.Configure(
                reference,
                GeoOrientationRequest.ForHeading(GeoHeading.FromDegrees(0)),
                Quaternion.identity);
            orientation.SetTransformTarget(target.transform, GeoLookMode.Horizontal);
            reference.SynchronizeBindings();
            var before = poi.transform.rotation;
            Object.Destroy(target);
            yield return null;
            yield return null;
            Assert.That(Quaternion.Angle(before, poi.transform.rotation), Is.LessThan(.001));
            Assert.That(orientation.LastError.Code, Is.EqualTo(GeoErrorCode.MissingLookTarget));
        }

        [UnityTest]
        public IEnumerator ReporterNeverTakesPositionOwnership()
        {
            Initialize();
            var reporter = poi.AddComponent<GeoPositionReporter>();
            reporter.Configure(reference, null, GeoCoordinateReference.Wgs84Ellipsoidal);
            poi.transform.position = new Vector3(10, 2, 30);
            var before = poi.transform.position;
            Assert.That(reporter.TrySample(out _, out _), Is.True);
            yield return null;
            Assert.That(poi.transform.position, Is.EqualTo(before));
            reference.Clear();
            Assert.That(reporter.HasValue, Is.False);
            Assert.That(poi.transform.position, Is.EqualTo(before));
        }

    }
}
