using System;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace SceneGeography.Editor
{
    internal sealed class GeoAnchorEditorGUI
    {
        static readonly string[] coordinateTypes = { "WGS84", "GCJ-02", "BD-09" };
        int outputIndex;
        bool expanded;

        internal void Draw(GeoAnchor anchor)
        {
            if (anchor == null)
            {
                return;
            }

            EditorGUILayout.Space();
            expanded = EditorGUILayout.Foldout(expanded, GeoEditorLocalization.Tr("Resolved Coordinate"), true);
            if (!expanded)
            {
                return;
            }

            EditorGUILayout.HelpBox(GeoEditorLocalization.Tr(
                "Target coordinate from Coordinate + Offset, not the object's current Transform. Uses the fixed calibration ENU axes and does not apply position.") + " " + GeoEditorLocalization.Tr(
                "Height is in meters, shown to 3 decimal places. Calculations and baking retain full precision."), MessageType.Info);
            outputIndex = EditorGUILayout.Popup(GeoEditorLocalization.Tr("View coordinate type"), outputIndex, coordinateTypes);
            var outputType = (GeoCoordinateType)(outputIndex + 1);
            if (GeoAnchorEditorUtility.TryResolve(anchor, outputType, out var coordinate, out var error))
            {
                Selectable("Latitude (degrees)", coordinate.LatitudeDegrees.ToString("G17", CultureInfo.InvariantCulture));
                Selectable("Longitude (degrees)", coordinate.LongitudeDegrees.ToString("G17", CultureInfo.InvariantCulture));
                Selectable("Height (meters)", FormatHeight(coordinate.HeightMeters));
                var height = coordinate.Reference.HeightReference;
                Selectable("Height reference", height.Kind.ToString());
                if (height.Kind == GeoHeightKind.RelativeToEllipsoidZero)
                {
                    Selectable("Ellipsoid zero (meters)", FormatHeight(height.EllipsoidZeroMeters));
                    Selectable("Assumed height zero", height.IsAssumed.ToString());
                }
            }
            else
            {
                EditorGUILayout.HelpBox(error.ToString(), MessageType.Warning);
            }

            // A failed display conversion must not prevent a valid bake in the input reference.
            bool canBake = anchor.coordinate != null && GeoAnchorEditorUtility.HasOffset(anchor) &&
                GeoAnchorEditorUtility.TryResolve(anchor, anchor.coordinate.horizontalType, out _, out _);
            using (new EditorGUI.DisabledScope(!canBake || Application.isPlaying))
            {
                if (GUILayout.Button(GeoEditorLocalization.Content("Bake Offset into Coordinate",
                    "Replace latitude, longitude and height in the original reference, then clear all offsets. Supports Undo; does not move the Transform.")))
                {
                    if (!GeoAnchorEditorUtility.TryBakeOffset(anchor, out error))
                    {
                        EditorGUILayout.HelpBox(error.ToString(), MessageType.Warning);
                    }
                }
            }
        }

        internal static string FormatHeight(double meters)
        {
            double rounded = Math.Round(meters, 3, MidpointRounding.AwayFromZero);
            return (rounded == 0 ? 0d : rounded).ToString("F3", CultureInfo.InvariantCulture);
        }

        static void Selectable(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(GeoEditorLocalization.Tr(label));
                EditorGUILayout.SelectableLabel(value, EditorStyles.textField,
                    GUILayout.Height(EditorGUIUtility.singleLineHeight));
            }
        }
    }
}
