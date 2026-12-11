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

        public object CreateSpurGear(CreateSpurGearRequest request)
        {
            ValidateGearRequest(request);
            var geometry = SpurGearGeometryBuilder.Build(request);
            if (request.bore_diameter_mm >= 2.0 * geometry.RootRadiusMm)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "轴孔直径必须小于齿根圆直径。",
                    "bore_diameter_mm=" + request.bore_diameter_mm,
                    400);
            }

            var doc = RequirePartDocument();
            var profileEntityCount = BuildGearSketch(doc, geometry, request.bore_diameter_mm);
            var feature = ExtrudeGear(doc, request.face_width_mm);
            var featureName = string.Format(
                "SpurGear_m{0:g}_z{1}",
                request.module_mm,
                request.teeth);
            feature.Name = featureName;
            doc.ForceRebuild3(false);
            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return BuildGearResult(request, geometry, featureName, profileEntityCount);
        }

        private static void ValidateGearRequest(CreateSpurGearRequest request)
        {
            ValidatePositive(request.module_mm, "module_mm");
            ValidatePositive(request.face_width_mm, "face_width_mm");
            ValidateFinite(request.pressure_angle_deg, "pressure_angle_deg");
            ValidateFinite(request.bore_diameter_mm, "bore_diameter_mm");

            if (request.teeth < 6 || request.teeth > 300)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "teeth 必须在 6 到 300 之间。",
                    "teeth=" + request.teeth,
                    400);
            }

            if (request.pressure_angle_deg < 10.0 || request.pressure_angle_deg > 35.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "pressure_angle_deg 必须在 10 到 35 度之间。",
                    "pressure_angle_deg=" + request.pressure_angle_deg,
                    400);
            }

            if (request.bore_diameter_mm < 0.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "bore_diameter_mm 不能小于 0。",
                    "bore_diameter_mm=" + request.bore_diameter_mm,
                    400);
            }
        }

        private static int BuildGearSketch(
            IModelDoc2 doc,
            SpurGearGeometry geometry,
            double boreDiameterMm)
        {
            var sketchManager = doc.SketchManager;
            if (sketchManager == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "无法获取草图管理器。",
                    "SketchManager is null.",
                    500);
            }

            doc.ClearSelection2(true);
            SelectDefaultPlane(doc, 0);
            sketchManager.InsertSketch(true);
            var oldAddToDatabase = sketchManager.AddToDB;
            var oldDisplayWhenAdded = sketchManager.DisplayWhenAdded;
            sketchManager.AddToDB = true;
            sketchManager.DisplayWhenAdded = false;

            var profileEntityCount = 0;
            try
            {
                profileEntityCount += CreateGearOutline(sketchManager, geometry.OutlinePointsMm);
                if (boreDiameterMm > 0.0)
                {
                    profileEntityCount += CreateGearBore(sketchManager, boreDiameterMm);
                }
            }
            finally
            {
                sketchManager.AddToDB = oldAddToDatabase;
                sketchManager.DisplayWhenAdded = oldDisplayWhenAdded;
                sketchManager.InsertSketch(true);
            }

            return profileEntityCount;
        }

        private static int CreateGearOutline(ISketchManager sketchManager, List<double[]> points)
        {
            for (var index = 0; index < points.Count; index++)
            {
                var start = points[index];
                var end = points[(index + 1) % points.Count];
                var line = sketchManager.CreateLine(
                    start[0] * MmToM,
                    start[1] * MmToM,
                    0.0,
                    end[0] * MmToM,
                    end[1] * MmToM,
                    0.0);
                if (line == null)
                {
                    throw new ApiException(
                        ErrorCodes.FeatureCreateFailed,
                        "齿轮齿廓草图创建失败。",
                        "CreateLine returned null at segment " + index,
                        500);
                }
            }

            return points.Count;
        }

        private static int CreateGearBore(ISketchManager sketchManager, double boreDiameterMm)
        {
            var circle = sketchManager.CreateCircleByRadius(
                0.0,
                0.0,
                0.0,
                boreDiameterMm * MmToM / 2.0);
            if (circle == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "齿轮轴孔草图创建失败。",
                    "CreateCircleByRadius returned null.",
                    500);
            }

            return 1;
        }

        private static IFeature ExtrudeGear(IModelDoc2 doc, double faceWidthMm)
        {
            var feature = doc.FeatureManager.FeatureExtrusion3(
                true,
                false,
                false,
                (int)swEndConditions_e.swEndCondBlind,
                0,
                faceWidthMm * MmToM,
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
                false);

            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "齿轮拉伸失败，请检查参数和草图状态。",
                    "FeatureExtrusion3 returned null.",
                    500);
            }

            return feature;
        }

    }
}
