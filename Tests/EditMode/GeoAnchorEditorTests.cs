using NUnit.Framework;
using SceneGeography.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SceneGeography.Tests
{
    public sealed class GeoAnchorEditorTests
    {
        GameObject host, root, poi;
        GeoReference reference;
        GeoCalibrationProfile profile;
        GeoAnchor anchor;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("Anchor preview reference");
            root = new GameObject("Anchor preview root");
            poi = new GameObject("Anchor preview POI");
            reference = host.AddComponent<GeoReference>();
            reference.TrySetRoot(root.transform, out _);
            reference.TrySetLocalFrameId(GeoTestData.FrameId, out _);
            profile = ScriptableObject.CreateInstance<GeoCalibrationProfile>();
            GeoTestData.FillProfile(profile, GeoCalibrationMode.Upright);
            Assert.That(profile.TryBuildRequest(out var request, out var error), Is.True, error.ToString());
            Assert.That(reference.TryInitialize(request, out _, out error), Is.True, error.ToString());
            anchor = poi.AddComponent<GeoAnchor>();
            anchor.startAutomatically = false;
            anchor.Configure(reference, new GeoPlacement(GeoTestData.Origin.ToCoordinate(), new GeoEnuOffset(12.3, -8.7, 4.2)));
            poi.transform.position = new Vector3(123, 456, 789);
        }

        [TearDown]
        public void TearDown()
        {
            Undo.ClearUndo(anchor);
            Object.DestroyImmediate(poi);
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(profile);
        }

        [TestCase(-8.9872628450393677E-07, "0.000")]
        [TestCase(0, "0.000")]
        [TestCase(-0.00049, "0.000")]
        [TestCase(0.00049, "0.000")]
        [TestCase(-0.0005, "-0.001")]
        [TestCase(12.34567, "12.346")]
        [TestCase(-12.34567, "-12.346")]
        public void HeightDisplayRoundsToMillimetersWithoutNegativeZero(double meters, string expected)
        {
            Assert.That(GeoAnchorEditorGUI.FormatHeight(meters), Is.EqualTo(expected));
        }

        [Test]
        public void OffsetPreviewNeverEditsInputHeightOrClampsRealCurvature()
        {
            var coordinate = GeoCoordinate.FromDegrees(GeoTestData.Origin.LatitudeDegrees,
                GeoTestData.Origin.LongitudeDegrees, 0, GeoCoordinateReference.Wgs84Ellipsoidal);
            anchor.SetPlacement(new GeoPlacement(coordinate));
            for (int i = 0; i < 10; i++)
            {
                anchor.eastOffsetMeters = i;
                Assert.That(GeoAnchorEditorUtility.TryResolve(anchor, GeoCoordinateType.Wgs84, out var resolved, out var error), Is.True, error.ToString());
                Assert.That(GeoAnchorEditorGUI.FormatHeight(resolved.HeightMeters), Is.EqualTo("0.000"));
                Assert.That(anchor.coordinate.heightMeters, Is.Zero);
            }

            anchor.eastOffsetMeters = 1000;
            Assert.That(GeoAnchorEditorUtility.TryResolve(anchor, GeoCoordinateType.Wgs84, out var curved, out _), Is.True);
            Assert.That(curved.HeightMeters, Is.GreaterThan(.01), "Fixed ENU horizontal offsets need not preserve ellipsoid height.");
            Assert.That(anchor.coordinate.heightMeters, Is.Zero);
        }

        [TestCase(GeoCoordinateType.Wgs84, false)]
        [TestCase(GeoCoordinateType.Gcj02, false)]
        [TestCase(GeoCoordinateType.Bd09, false)]
        [TestCase(GeoCoordinateType.Wgs84, true)]
        [TestCase(GeoCoordinateType.Gcj02, true)]
        [TestCase(GeoCoordinateType.Bd09, true)]
        public void BakePreservesPositionAndReferenceWithOneUndo(GeoCoordinateType type, bool relative)
        {
            var height = relative ? GeoHeightReference.RelativeToEllipsoidZero(8.5, true) : GeoHeightReference.Ellipsoidal;
            var output = new GeoCoordinateReference(type, height);
            Assert.That(GeoCoordinateConverter.CreateDefault().TryConvert(GeoTestData.Origin.ToCoordinate(), output, out var input, out var error), Is.True, error.ToString());
            anchor.SetPlacement(new GeoPlacement(input, new GeoEnuOffset(12.3, -8.7, 4.2)));
            anchor.TryGetPlacement(out var placement, out _);
            reference.TryGetLocalPosition(placement, out var before, out _);
            string original = EditorJsonUtility.ToJson(anchor);
            string profileJson = JsonUtility.ToJson(profile);
            long version = reference.CalibrationVersion;
            var transform = poi.transform.position;
            Assert.That(GeoAnchorEditorUtility.TryResolve(anchor, GeoCoordinateType.Wgs84, out _, out error), Is.True, error.ToString());
            Assert.That(EditorJsonUtility.ToJson(anchor), Is.EqualTo(original));
            Assert.That(GeoAnchorEditorUtility.TryBakeOffset(anchor, out error), Is.True, error.ToString());
            Assert.That(GeoAnchorEditorUtility.HasOffset(anchor), Is.False);
            Assert.That(anchor.coordinate.horizontalType, Is.EqualTo(type));
            Assert.That(anchor.coordinate.heightKind, Is.EqualTo(height.Kind));
            Assert.That(anchor.coordinate.ellipsoidZeroMeters, Is.EqualTo(height.EllipsoidZeroMeters));
            Assert.That(anchor.coordinate.assumedHeightZero, Is.EqualTo(height.IsAssumed));
            anchor.TryGetPlacement(out placement, out _);
            reference.TryGetLocalPosition(placement, out var after, out _);
            double toleranceMeters = type == GeoCoordinateType.Wgs84 ? .00001 : .01;
            Assert.That((after - before).Magnitude / 1.25, Is.LessThan(toleranceMeters),
                "Compare in real meters using the converter's published 1 cm GCJ/BD inverse tolerance.");
            Assert.That(poi.transform.position, Is.EqualTo(transform));
            Assert.That(reference.CalibrationVersion, Is.EqualTo(version));
            Assert.That(JsonUtility.ToJson(profile), Is.EqualTo(profileJson));
            string baked = EditorJsonUtility.ToJson(anchor);
            Assert.That(GeoAnchorEditorUtility.TryBakeOffset(anchor, out error), Is.True);
            Assert.That(EditorJsonUtility.ToJson(anchor), Is.EqualTo(baked));
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.That(EditorJsonUtility.ToJson(anchor), Is.EqualTo(original));
        }

        [Test]
        public void PreviewUsesDoubleLocalMappingInsteadOfCurrentTransform()
        {
            Assert.That(GeoAnchorEditorUtility.TryResolve(anchor, GeoCoordinateType.Wgs84, out var before, out var error), Is.True, error.ToString());
            root.transform.position = new Vector3(1e8f, -1e8f, 1e8f);
            root.transform.localScale = new Vector3(1, 2, 3);
            poi.transform.position = Vector3.zero;
            Assert.That(GeoAnchorEditorUtility.TryResolve(anchor, GeoCoordinateType.Wgs84, out var after, out error), Is.True, error.ToString());
            Assert.That(after.LatitudeDegrees, Is.EqualTo(before.LatitudeDegrees));
            Assert.That(after.LongitudeDegrees, Is.EqualTo(before.LongitudeDegrees));
            Assert.That(after.HeightMeters, Is.EqualTo(before.HeightMeters));
            Assert.That(anchor.HasAppliedPosition, Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void FailedBakePreservesEverySerializedField(int failure)
        {
            if (failure == 0) reference.Clear();
            if (failure == 1) anchor.coordinate.horizontalType = GeoCoordinateType.Unspecified;
            if (failure == 2) anchor.upOffsetMeters = double.NaN;
            if (failure == 3)
            {
                anchor.coordinate.heightKind = GeoHeightKind.Orthometric;
                anchor.coordinate.heightModelId = "unavailable";
            }
            if (failure == 4)
            {
                profile.options.limitDistance = true;
                profile.options.maximumDistanceMeters = 300;
                profile.TryBuildRequest(out var request, out _);
                Assert.That(reference.TryInitialize(request, out _, out _), Is.True);
                anchor.eastOffsetMeters = 10000;
            }
            if (failure == 5)
            {
                var serialized = new SerializedObject(anchor);
                serialized.FindProperty("reference").objectReferenceValue = null;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            string original = EditorJsonUtility.ToJson(anchor);
            var transform = poi.transform.position;
            Assert.That(GeoAnchorEditorUtility.TryBakeOffset(anchor, out _), Is.False);
            Assert.That(EditorJsonUtility.ToJson(anchor), Is.EqualTo(original));
            Assert.That(poi.transform.position, Is.EqualTo(transform));
        }
        [Test]
        public void UnsupportedViewDoesNotPreventBakingInTheInputReference()
        {
            anchor.SetPlacement(new GeoPlacement(GeoCoordinate.FromDegrees(40, -120, 15,
                GeoCoordinateReference.Wgs84Ellipsoidal), new GeoEnuOffset(2, 3, 4)));
            string original = EditorJsonUtility.ToJson(anchor);
            Assert.That(GeoAnchorEditorUtility.TryResolve(anchor, GeoCoordinateType.Gcj02, out _, out var error), Is.False);
            Assert.That(error.Code, Is.EqualTo(GeoErrorCode.UnsupportedCoordinateRegion));
            Assert.That(EditorJsonUtility.ToJson(anchor), Is.EqualTo(original));
            Assert.That(GeoAnchorEditorUtility.TryBakeOffset(anchor, out error), Is.True, error.ToString());
            Assert.That(anchor.coordinate.horizontalType, Is.EqualTo(GeoCoordinateType.Wgs84));
        }

        [Test]
        public void BakeRecordsPrefabOverridesWithoutChangingThePrefabAsset()
        {
            string name = "__GeoAnchorBake_" + System.Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", name);
            string path = "Assets/" + name + "/Anchor.prefab";
            var template = new GameObject("Prefab Anchor");
            GameObject instance = null;
            try
            {
                var templateAnchor = template.AddComponent<GeoAnchor>();
                anchor.TryGetPlacement(out var placement, out _);
                templateAnchor.SetPlacement(placement);
                var prefab = PrefabUtility.SaveAsPrefabAsset(template, path);
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var value = instance.GetComponent<GeoAnchor>();
                value.Configure(reference, placement);
                PrefabUtility.RecordPrefabInstancePropertyModifications(value);
                string original = EditorJsonUtility.ToJson(value);
                Assert.That(GeoAnchorEditorUtility.TryBakeOffset(value, out var error), Is.True, error.ToString());
                Assert.That(GeoAnchorEditorUtility.HasOffset(value), Is.False);
                var modifications = PrefabUtility.GetPropertyModifications(instance);
                Assert.That(System.Array.Exists(modifications, x => x.propertyPath == "eastOffsetMeters" && x.value == "0"), Is.True);
                Assert.That(prefab.GetComponent<GeoAnchor>().eastOffsetMeters, Is.EqualTo(placement.Offset.EastMeters));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(EditorJsonUtility.ToJson(value), Is.EqualTo(original));
                Undo.ClearUndo(value);
            }
            finally
            {
                if (instance != null) Object.DestroyImmediate(instance);
                Object.DestroyImmediate(template);
                AssetDatabase.DeleteAsset("Assets/" + name);
            }
        }

    }
}
