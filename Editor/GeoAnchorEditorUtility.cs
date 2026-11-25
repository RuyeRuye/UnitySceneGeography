using UnityEditor;
using UnityEngine;

namespace SceneGeography.Editor
{
    internal static class GeoAnchorEditorUtility
    {
        internal static bool HasOffset(GeoAnchor anchor) => anchor != null &&
            (anchor.eastOffsetMeters != 0 || anchor.northOffsetMeters != 0 || anchor.upOffsetMeters != 0);

        internal static bool TryResolve(
            GeoAnchor anchor, GeoCoordinateType outputType, out GeoCoordinate coordinate, out GeoError error)
        {
            coordinate = default;
            if (anchor == null || anchor.Reference == null)
            {
                error = new GeoError(GeoErrorCode.MissingReference, "Assign a geographic Reference.");
                return false;
            }

            if (outputType < GeoCoordinateType.Wgs84 || outputType > GeoCoordinateType.Bd09)
            {
                error = new GeoError(GeoErrorCode.UnsupportedCoordinateType, "Select WGS84, GCJ-02 or BD-09.");
                return false;
            }

            if (!anchor.TryGetPlacement(out var placement, out error) ||
                !anchor.Reference.TryCaptureLocalMapping(out var mapping, out error) ||
                !mapping.TryGetLocalPosition(placement, out var local, out error))
            {
                return false;
            }

            var outputReference = new GeoCoordinateReference(outputType, placement.Coordinate.Reference.HeightReference);
            return mapping.TryLocalToCoordinate(local, outputReference, out coordinate, out error);
        }

        internal static bool TryBakeOffset(GeoAnchor anchor, out GeoError error)
        {
            error = default;
            if (anchor == null || Application.isPlaying)
            {
                error = new GeoError(GeoErrorCode.InvalidConfiguration, "Bake offsets on a valid Anchor in Edit mode.");
                return false;
            }

            if (!HasOffset(anchor))
            {
                return true;
            }

            var type = anchor.coordinate == null ? GeoCoordinateType.Unspecified : anchor.coordinate.horizontalType;
            if (!TryResolve(anchor, type, out var resolved, out error))
            {
                return false;
            }

            // One serialized transaction: Undo, scene dirtiness, validation and prefab overrides.
            // Preserve reference metadata, including inactive fields; only replace numeric input.
            var serialized = new SerializedObject(anchor);
            serialized.Update();
            var input = serialized.FindProperty("coordinate");
            input.FindPropertyRelative("latitudeDegrees").doubleValue = resolved.LatitudeDegrees;
            input.FindPropertyRelative("longitudeDegrees").doubleValue = resolved.LongitudeDegrees;
            input.FindPropertyRelative("heightMeters").doubleValue = resolved.HeightMeters;
            serialized.FindProperty("eastOffsetMeters").doubleValue = 0;
            serialized.FindProperty("northOffsetMeters").doubleValue = 0;
            serialized.FindProperty("upOffsetMeters").doubleValue = 0;
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Bake geographic offset");
            serialized.ApplyModifiedProperties();
            return true;
        }
    }
}
