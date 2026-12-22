using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SceneGeography.Editor
{
    internal sealed partial class GeoCalibrationWorkbenchModel
    {
        // null 表示恢复整个目标资产。采集勾选属于场景 → 配置，不能用来决定反向覆盖范围。
        internal bool RestoreMarkers(string id, Func<string, bool> confirm)
        {
            Error = null;
            if (Application.isPlaying || Profile == null || !GeoCalibrationWorkbenchData.IsSceneComponent(Reference))
                return Fail(GeoEditorLocalization.Tr("Select a Reference and Profile in Edit mode."));
            if (SourceChanged || PointEdits.HasChanges || ReplacePoints)
                return Fail(GeoEditorLocalization.Tr("Reload external changes or resolve pending point edits before restoring."));
            if (!Reference.TryCaptureRootPosition(Vector3.zero, out _, out var error)) return Fail(error.ToString());

            var root = Reference.Root;
            var points = (Profile.points ?? Array.Empty<GeoControlPointSettings>())
                .Where(x => id == null || x?.id == id).ToArray();
            if (Profile.schemaVersion != 1 || points.Length == 0 || points.Any(x => x == null || string.IsNullOrWhiteSpace(x.id)) ||
                points.GroupBy(x => x.id).Any(x => x.Count() > 1))
                return Fail(GeoEditorLocalization.Tr("Select valid Profile points with unique IDs."));

            var markers = GeoCalibrationWorkbenchData.Markers().Where(x => x.reference == Reference).ToLookup(x => x.pointId);
            var changes = new List<(GeoControlPointSettings point, GeoControlPointMarker marker, Vector3 local)>();
            var lines = new List<string>();
            // 整批预检通过后才修改。Root 未初始化也能恢复，坐标已经是 Root 局部值，不能再走地理转换。
            foreach (var point in points)
            {
                if (!point.TryBuild(out _, out error)) return Fail(point.id + ": " + error);
                if (markers[point.id].Count() > 1) return Fail(GeoEditorLocalization.Tr("Duplicate scene Point ID: ") + point.id);
                var marker = markers[point.id].FirstOrDefault();
                var parent = marker == null ? root : marker.transform.parent;
                if (parent != null && parent.localToWorldMatrix.determinant == 0)
                    return Fail(GeoEditorLocalization.Tr("Invalid Marker parent transform: ") + point.id);
                var local = GeoCalibrationWorkbenchData.MarkerLocalPosition(point, root, parent);
                if (marker != null)
                {
                    if (marker.TryCapture(out var captured, out _) &&
                        GeoCalibrationWorkbenchData.SamePoint(point, GeoCalibrationWorkbenchData.CapturedSettings(marker, captured, point))) continue;
                    var transform = marker.transform;
                    // 不能通过移动 Root、Reference 或共用 Transform 的多个 Marker 来恢复单个控制点。
                    if ((root != null && root.IsChildOf(transform)) || Reference.transform.IsChildOf(transform) ||
                        marker.GetComponentsInChildren<GeoControlPointMarker>(true).Length > 1 ||
                        marker.GetComponentInChildren<GeoReference>(true) != null || marker.GetComponentInChildren<GeoBindingBehaviour>(true) != null)
                        return Fail(GeoEditorLocalization.Tr("Cannot move a Marker sharing a hierarchy with another geographic component: ") + point.id);
                }
                if (!GeoUnity.Finite(local)) return Fail(GeoEditorLocalization.Tr("Invalid local position: ") + point.id);
                lines.Add(marker == null ? GeoEditorLocalization.Tr("Create: ") + point.id :
                    GeoEditorLocalization.Tr("Overwrite: ") + point.id + " · " + GeoCalibrationSceneEntry.HierarchyPath(marker.transform) +
                    (GeoCalibrationWorkbenchData.IsVisibleMarker(marker) ? "" : GeoEditorLocalization.Tr(" · Hidden or disabled")));
                changes.Add((point, marker, local));
            }

            if (changes.Count == 0) return true;
            if (!confirm(string.Join(Environment.NewLine, lines))) return false;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            const string action = "Restore geographic Markers";
            Undo.SetCurrentGroupName(action);
            try
            {
                foreach (var change in changes)
                {
                    var marker = change.marker;
                    var point = change.point;
                    if (marker == null)
                    {
                        var go = new GameObject(point.id);
                        Undo.RegisterCreatedObjectUndo(go, action);
                        SceneManager.MoveGameObjectToScene(go, root == null ? Reference.gameObject.scene : root.gameObject.scene);
                        if (root != null) Undo.SetTransformParent(go.transform, root, action);
                        marker = Undo.AddComponent<GeoControlPointMarker>(go);
                    }
                    Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { marker, marker.transform }, action);
                    marker.reference = Reference;
                    marker.pointId = point.id;
                    marker.role = point.role;
                    marker.weight = point.weight;
                    marker.coordinate = GeoCalibrationWorkbenchData.CopyPoint(point).coordinate;
                    marker.transform.localPosition = change.local;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(marker.transform);
                }
                Undo.CollapseUndoOperations(group);
                Invalidate();
                return true;
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(group);
                return Fail(exception.Message);
            }
        }
    }

    public sealed partial class GeoCalibrationWorkbench
    {
        void RestoreFromProfile(string id)
        {
            bool changed = false;
            bool success = model.RestoreMarkers(id, lines =>
            {
                changed = EditorUtility.DisplayDialog(GeoEditorLocalization.Tr("Restore Markers from Profile"),
                    profile.name + " → " + reference.name + "\n" + lines + "\n" +
                    GeoEditorLocalization.Tr("This updates scene positions and Marker data. Extra objects are kept. Undo is available."),
                    GeoEditorLocalization.Tr("Restore"), GeoEditorLocalization.Tr("Cancel"));
                return changed;
            });
            if (!success && model.Error == null) return;
            if (success && changed) ReadScene(false);
            Run(() => success, GeoEditorLocalization.Tr(changed ? "Scene Markers restored. Profile unchanged." : "Markers already match the Profile."));
        }
    }
}
