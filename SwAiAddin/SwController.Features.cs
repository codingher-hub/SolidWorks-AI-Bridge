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
        public object ExtrudeSketch(ExtrudeSketchRequest request)
        {
            ValidateExtrudeSketchRequest(request);
            var doc = RequirePartDocument();
            var sketchFeature = SelectSketchFeature(doc, request.sketch_name);
            var feature = request.is_cut
                ? CreateExtrudeCut(doc, request, sketchFeature)
                : CreateExtrudeBoss(doc, request, sketchFeature);
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "草图拉伸失败，请检查草图是否闭合以及深度和方向。",
                    "Feature creation returned null.",
                    500);
            }

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "sketch_name", request.sketch_name },
                { "type", request.is_cut ? "cut" : "boss" },
                { "through_all", request.through_all },
                { "depth_mm", request.through_all ? 0.0 : request.depth_mm },
                { "draft_angle_deg", request.draft_angle_deg },
                { "reverse", request.reverse }
            };
        }

        private static void ValidateExtrudeSketchRequest(ExtrudeSketchRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.sketch_name))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "sketch_name 不能为空。",
                    "sketch_name is empty.",
                    400);
            }

            if (!request.through_all)
            {
                ValidatePositive(request.depth_mm, "depth_mm");
            }

            ValidateFinite(request.draft_angle_deg, "draft_angle_deg");
            if (request.draft_angle_deg < 0.0 || request.draft_angle_deg >= 89.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "draft_angle_deg 必须大于等于 0 并小于 89 度。",
                    "draft_angle_deg=" + request.draft_angle_deg,
                    400);
            }
        }

        private static IFeature SelectSketchFeature(IModelDoc2 doc, string sketchName)
        {
            var sketchFeature = GetFeature(doc, sketchName);
            if (!sketchFeature.Select2(false, 0))
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "选择草图失败，请确认草图名来自当前模型。",
                    "IFeature.Select2 returned false.",
                    400);
            }

            return sketchFeature;
        }

        public object RevolveSketch(RevolveSketchRequest request)
        {
            ValidateRevolveSketchRequest(request);
            var doc = RequirePartDocument();
            var sketchFeature = SelectRevolveInputs(doc, request);
            var feature = CreateRevolveFeature(doc, request, sketchFeature);
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "旋转特征创建失败，请检查草图、旋转轴和角度。",
                    "FeatureRevolve2 returned null.",
                    500);
            }

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "sketch_name", request.sketch_name },
                { "axis_edge_id", request.axis_edge_id },
                { "angle_deg", request.angle_deg },
                { "type", request.is_cut ? "revolve_cut" : "revolve_boss" },
                { "reverse", request.reverse }
            };
        }

        private static void ValidateRevolveSketchRequest(RevolveSketchRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.sketch_name))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "sketch_name 不能为空。",
                    "sketch_name is empty.",
                    400);
            }

            ValidateFinite(request.angle_deg, "angle_deg");
            if (request.angle_deg <= 0.0 || request.angle_deg > 360.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "angle_deg 必须大于 0 且不超过 360 度。",
                    "angle_deg=" + request.angle_deg,
                    400);
            }
        }
    }
}
