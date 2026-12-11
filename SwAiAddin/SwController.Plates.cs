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

        public object CreatePlate(CreatePlateRequest request)
        {
            ValidatePositive(request.length_mm, "length_mm");
            ValidatePositive(request.width_mm, "width_mm");
            ValidatePositive(request.thickness_mm, "thickness_mm");
            ValidateCornerRadius(request.length_mm, request.width_mm, request.corner_radius_mm);

            var doc = RequirePartDocument();
            var featureName = CreatePlateFeature(
                doc,
                request.length_mm,
                request.width_mm,
                request.thickness_mm,
                request.corner_radius_mm);

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);

            return new Dictionary<string, object>
            {
                { "feature_name", featureName },
                { "length_mm", request.length_mm },
                { "width_mm", request.width_mm },
                { "thickness_mm", request.thickness_mm },
                { "corner_radius_mm", request.corner_radius_mm }
            };
        }

        public object CreateMountingPlate(CreateMountingPlateRequest request)
        {
            ValidateMountingPlateRequest(request);
            var doc = RequirePartDocument();
            var plateFeatureName = CreatePlateFeature(
                doc,
                request.length_mm,
                request.width_mm,
                request.thickness_mm,
                request.corner_radius_mm);
            var topFace = FindTopPlanarFace(doc);
            var holes = BuildMountingHoles(request);
            var holeFeatureName = CutCirclesOnFaceCore(
                doc,
                topFace,
                holes,
                request.hole_diameter_mm,
                request.through_all,
                request.thickness_mm,
                false);

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "plate_feature_name", plateFeatureName },
                { "hole_feature_name", holeFeatureName },
                { "length_mm", request.length_mm },
                { "width_mm", request.width_mm },
                { "thickness_mm", request.thickness_mm },
                { "corner_radius_mm", request.corner_radius_mm },
                { "hole_diameter_mm", request.hole_diameter_mm },
                { "hole_inset_mm", request.hole_inset_mm },
                { "hole_count", holes.Count },
                { "holes", holes }
            };
        }

        private static void ValidateMountingPlateRequest(CreateMountingPlateRequest request)
        {
            ValidatePositive(request.length_mm, "length_mm");
            ValidatePositive(request.width_mm, "width_mm");
            ValidatePositive(request.thickness_mm, "thickness_mm");
            ValidateCornerRadius(request.length_mm, request.width_mm, request.corner_radius_mm);
            ValidatePositive(request.hole_diameter_mm, "hole_diameter_mm");
            ValidatePositive(request.hole_inset_mm, "hole_inset_mm");
            var holeRadius = request.hole_diameter_mm / 2.0;
            var halfMin = Math.Min(request.length_mm, request.width_mm) / 2.0;
            if (request.hole_inset_mm <= holeRadius || request.hole_inset_mm >= halfMin)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "hole_inset_mm 必须大于孔半径，并小于底板短边的一半。",
                    "hole_inset_mm=" + request.hole_inset_mm,
                    400);
            }

            if (request.corner_radius_mm <= request.hole_inset_mm)
            {
                return;
            }

            var distance = Math.Sqrt(2.0) * (request.corner_radius_mm - request.hole_inset_mm);
            if (distance + holeRadius > request.corner_radius_mm)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "安装孔距离圆角太近，会破坏圆角边缘。",
                    "Increase hole_inset_mm or reduce corner_radius_mm.",
                    400);
            }
        }

        private static List<HoleCenter> BuildMountingHoles(CreateMountingPlateRequest request)
        {
            var x = request.length_mm / 2.0 - request.hole_inset_mm;
            var z = request.width_mm / 2.0 - request.hole_inset_mm;
            return new List<HoleCenter>
            {
                new HoleCenter { x_mm = -x, y_mm = request.thickness_mm, z_mm = -z },
                new HoleCenter { x_mm = x, y_mm = request.thickness_mm, z_mm = -z },
                new HoleCenter { x_mm = x, y_mm = request.thickness_mm, z_mm = z },
                new HoleCenter { x_mm = -x, y_mm = request.thickness_mm, z_mm = z }
            };
        }

        private static string CreatePlateFeature(
            IModelDoc2 doc,
            double lengthMm,
            double widthMm,
            double thicknessMm,
            double cornerRadiusMm)
        {
            doc.ClearSelection2(true);
            SelectDefaultPlane(doc, 1);
            var sketchManager = doc.SketchManager;
            if (sketchManager == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "无法获取草图管理器。",
                    "SketchManager is null.",
                    500);
            }

            sketchManager.InsertSketch(true);
            CreatePlateProfile(sketchManager, lengthMm, widthMm, cornerRadiusMm);
            sketchManager.InsertSketch(true);
            return ExtrudePlate(doc, thicknessMm);
        }

        private static string ExtrudePlate(IModelDoc2 doc, double thicknessMm)
        {
            var feature = doc.FeatureManager.FeatureExtrusion3(
                true,
                false,
                false,
                (int)swEndConditions_e.swEndCondBlind,
                0,
                thicknessMm * MmToM,
                0.0,
                false,
                false,
                false,
                false,
                0.0,
                0.0,
                false,
                false,
                false,
                false,
                true,
                true,
                true,
                (int)swStartConditions_e.swStartSketchPlane,
                0.0,
                false) as IFeature;
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "底板拉伸失败，请检查尺寸和圆角参数。",
                    "FeatureExtrusion3 returned null.",
                    500);
            }

            return feature.Name;
        }

    }
}
