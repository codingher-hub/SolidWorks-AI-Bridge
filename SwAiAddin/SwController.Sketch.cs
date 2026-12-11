using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {

        public object CreateSketchOnFace(CreateSketchOnFaceRequest request)
        {
            var doc = RequirePartDocument();
            if (doc.SketchManager.ActiveSketch != null)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "已有活动草图，请先结束当前草图。",
                    "SketchManager.ActiveSketch is not null.",
                    400);
            }

            var face = GetCachedFace(doc, request.face_id);
            var entity = face as IEntity;
            if (entity == null || !entity.Select4(false, null))
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "选择草图基准面失败，请重新扫描模型。",
                    "IEntity.Select4 returned false.",
                    400);
            }

            doc.SketchManager.InsertSketch(true);
            return new Dictionary<string, object>
            {
                { "sketch_base", "face" },
                { "face_id", request.face_id },
                { "active", doc.SketchManager.ActiveSketch != null }
            };
        }

        public object CreateSketchOnPlane(CreateSketchOnPlaneRequest request)
        {
            if (request.plane_index < 0 || request.plane_index > 2)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "plane_index 只能是 0、1、2。",
                    "plane_index=" + request.plane_index,
                    400);
            }

            var doc = RequirePartDocument();
            if (doc.SketchManager.ActiveSketch != null)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "已有活动草图，请先结束当前草图。",
                    "SketchManager.ActiveSketch is not null.",
                    400);
            }

            SelectDefaultPlane(doc, request.plane_index);
            doc.SketchManager.InsertSketch(true);
            return new Dictionary<string, object>
            {
                { "sketch_base", "plane" },
                { "plane_index", request.plane_index },
                { "active", doc.SketchManager.ActiveSketch != null }
            };
        }

        public object SketchLine(SketchLineRequest request, bool centerline)
        {
            ValidateFinite(request.start_x_mm, "start_x_mm");
            ValidateFinite(request.start_y_mm, "start_y_mm");
            ValidateFinite(request.start_z_mm, "start_z_mm");
            ValidateFinite(request.end_x_mm, "end_x_mm");
            ValidateFinite(request.end_y_mm, "end_y_mm");
            ValidateFinite(request.end_z_mm, "end_z_mm");

            var doc = RequirePartDocument();
            var sketch = GetActiveSketch(doc);
            var start = ToSketchCoordinates(
                sketch,
                request.start_x_mm,
                request.start_y_mm,
                request.start_z_mm);
            var end = ToSketchCoordinates(
                sketch,
                request.end_x_mm,
                request.end_y_mm,
                request.end_z_mm);

            var segment = centerline
                ? doc.SketchManager.CreateCenterLine(start[0], start[1], 0.0, end[0], end[1], 0.0)
                : doc.SketchManager.CreateLine(start[0], start[1], 0.0, end[0], end[1], 0.0);
            if (segment == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    centerline ? "草图中心线创建失败。" : "草图直线创建失败。",
                    "SketchManager line creation returned null.",
                    500);
            }

            var dx = request.end_x_mm - request.start_x_mm;
            var dy = request.end_y_mm - request.start_y_mm;
            var dz = request.end_z_mm - request.start_z_mm;
            var length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            return new Dictionary<string, object>
            {
                { "entity_type", centerline ? "centerline" : "line" },
                { "length_mm", Round(length) },
                { "start_mm", new[] { request.start_x_mm, request.start_y_mm, request.start_z_mm } },
                { "end_mm", new[] { request.end_x_mm, request.end_y_mm, request.end_z_mm } }
            };
        }

        public object SketchCircle(SketchCircleRequest request)
        {
            ValidateFinite(request.center_x_mm, "center_x_mm");
            ValidateFinite(request.center_y_mm, "center_y_mm");
            ValidateFinite(request.center_z_mm, "center_z_mm");
            ValidatePositive(request.radius_mm, "radius_mm");

            var doc = RequirePartDocument();
            var sketch = GetActiveSketch(doc);
            var center = ToSketchCoordinates(
                sketch,
                request.center_x_mm,
                request.center_y_mm,
                request.center_z_mm);
            var segment = doc.SketchManager.CreateCircleByRadius(
                center[0],
                center[1],
                0.0,
                request.radius_mm * MmToM);
            if (segment == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "草图圆创建失败。",
                    "CreateCircleByRadius returned null.",
                    500);
            }

            return new Dictionary<string, object>
            {
                { "entity_type", "circle" },
                { "radius_mm", request.radius_mm },
                { "diameter_mm", Round(request.radius_mm * 2.0) },
                { "center_mm", new[] { request.center_x_mm, request.center_y_mm, request.center_z_mm } }
            };
        }

        public object SketchRectangle(SketchRectangleRequest request)
        {
            ValidateFinite(request.center_x_mm, "center_x_mm");
            ValidateFinite(request.center_y_mm, "center_y_mm");
            ValidateFinite(request.center_z_mm, "center_z_mm");
            ValidatePositive(request.length_mm, "length_mm");
            ValidatePositive(request.width_mm, "width_mm");

            var doc = RequirePartDocument();
            var sketch = GetActiveSketch(doc);
            var center = ToSketchCoordinates(
                sketch,
                request.center_x_mm,
                request.center_y_mm,
                request.center_z_mm);
            var halfLength = request.length_mm * MmToM / 2.0;
            var halfWidth = request.width_mm * MmToM / 2.0;
            var rectangle = doc.SketchManager.CreateCornerRectangle(
                center[0] - halfLength,
                center[1] - halfWidth,
                0.0,
                center[0] + halfLength,
                center[1] + halfWidth,
                0.0);
            if (rectangle == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "草图矩形创建失败。",
                    "CreateCornerRectangle returned null.",
                    500);
            }

            return new Dictionary<string, object>
            {
                { "entity_type", "rectangle" },
                { "length_mm", request.length_mm },
                { "width_mm", request.width_mm },
                { "center_mm", new[] { request.center_x_mm, request.center_y_mm, request.center_z_mm } }
            };
        }

    }
}
