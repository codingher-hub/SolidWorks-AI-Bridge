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
        public object ExtrudeCircleOnFace(ExtrudeCircleRequest request)
        {
            ValidateCircleOnFaceRequest(request);
            var doc = RequirePartDocument();
            var face = GetCachedFace(doc, request.face_id);
            CreateCircleOnFaceSketch(doc, face, request);
            var feature = CreateFaceExtrusionFeature(
                doc,
                request.is_cut,
                request.reverse,
                request.depth_mm,
                request.is_cut ? "拉伸切除失败，请检查深度和方向。" : "拉伸凸台失败，请检查深度和方向。");

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "face_id", request.face_id },
                { "center_mm", new[] { request.center_x_mm, request.center_y_mm, request.center_z_mm } },
                { "radius_mm", request.radius_mm },
                { "depth_mm", request.depth_mm },
                { "type", request.is_cut ? "cut" : "boss" }
            };
        }

        public object ExtrudeRectangleOnFace(ExtrudeRectangleRequest request)
        {
            ValidateRectangleOnFaceRequest(request);
            var doc = RequirePartDocument();
            var face = GetCachedFace(doc, request.face_id);
            CreateRectangleOnFaceSketch(doc, face, request);
            var feature = CreateFaceExtrusionFeature(
                doc,
                request.is_cut,
                request.reverse,
                request.depth_mm,
                request.is_cut ? "矩形凹槽切除失败，请检查尺寸和方向。" : "矩形凸台拉伸失败，请检查尺寸和方向。");

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "face_id", request.face_id },
                { "center_mm", new[] { request.center_x_mm, request.center_y_mm, request.center_z_mm } },
                { "length_mm", request.length_mm },
                { "width_mm", request.width_mm },
                { "depth_mm", request.depth_mm },
                { "type", request.is_cut ? "pocket" : "boss" }
            };
        }

        private static void ValidateCircleOnFaceRequest(ExtrudeCircleRequest request)
        {
            ValidatePositive(request.radius_mm, "radius_mm");
            ValidatePositive(request.depth_mm, "depth_mm");
            ValidateFinite(request.center_x_mm, "center_x_mm");
            ValidateFinite(request.center_y_mm, "center_y_mm");
            ValidateFinite(request.center_z_mm, "center_z_mm");
        }

        private static void ValidateRectangleOnFaceRequest(ExtrudeRectangleRequest request)
        {
            ValidatePositive(request.length_mm, "length_mm");
            ValidatePositive(request.width_mm, "width_mm");
            ValidatePositive(request.depth_mm, "depth_mm");
            ValidateFinite(request.center_x_mm, "center_x_mm");
            ValidateFinite(request.center_y_mm, "center_y_mm");
            ValidateFinite(request.center_z_mm, "center_z_mm");
        }
    }
}
