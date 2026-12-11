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

        public object CutCirclesOnFace(CutCirclesRequest request)
        {
            ValidateCutCirclesRequest(request);
            var doc = RequirePartDocument();
            var face = GetCachedFace(doc, request.face_id);
            var featureName = CutCirclesOnFaceCore(
                doc,
                face,
                request.holes,
                request.diameter_mm,
                request.through_all,
                request.depth_mm,
                request.reverse);

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "feature_name", featureName },
                { "face_id", request.face_id },
                { "hole_count", request.holes.Count },
                { "diameter_mm", request.diameter_mm },
                { "through_all", request.through_all }
            };
        }

        private static void ValidateCutCirclesRequest(CutCirclesRequest request)
        {
            ValidatePositive(request.diameter_mm, "diameter_mm");
            if (request.holes == null || request.holes.Count < 1 || request.holes.Count > 50)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "holes 数量必须在 1 到 50 之间。",
                    "holes=" + (request.holes == null ? "null" : request.holes.Count.ToString()),
                    400);
            }

            if (!request.through_all)
            {
                ValidatePositive(request.depth_mm, "depth_mm");
            }

            foreach (var hole in request.holes)
            {
                if (hole == null)
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "holes 中不能有空项。",
                        "A hole entry is null.",
                        400);
                }

                ValidateFinite(hole.x_mm, "x_mm");
                ValidateFinite(hole.y_mm, "y_mm");
                ValidateFinite(hole.z_mm, "z_mm");
            }
        }

        private string CutCirclesOnFaceCore(
            IModelDoc2 doc,
            IFace2 face,
            List<HoleCenter> holes,
            double diameterMm,
            bool throughAll,
            double depthMm,
            bool reverse)
        {
            ValidatePlanarFace(face);
            var sketch = BeginFaceSketch(doc, face);
            CreateHoleCircles(doc.SketchManager, sketch, holes, diameterMm);
            doc.SketchManager.InsertSketch(true);
            return CreateCircleCutFeature(doc, throughAll, depthMm, reverse);
        }

        private static void ValidatePlanarFace(IFace2 face)
        {
            var surface = face.GetSurface() as ISurface;
            if (surface == null || !surface.IsPlane())
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "圆孔只能切在平面实体面上。",
                    "Target face is not planar.",
                    400);
            }
        }

        private void CreateHoleCircles(
            ISketchManager sketchManager,
            ISketch sketch,
            List<HoleCenter> holes,
            double diameterMm)
        {
            var radiusMeters = diameterMm * MmToM / 2.0;
            foreach (var hole in holes)
            {
                var local = ToSketchCoordinates(sketch, hole.x_mm, hole.y_mm, hole.z_mm);
                var circle = sketchManager.CreateCircleByRadius(
                    local[0],
                    local[1],
                    0.0,
                    radiusMeters);
                if (circle == null)
                {
                    throw new ApiException(
                        ErrorCodes.FeatureCreateFailed,
                        "圆孔草图创建失败。",
                        "CreateCircleByRadius returned null.",
                        500);
                }
            }
        }

        private static string CreateCircleCutFeature(
            IModelDoc2 doc,
            bool throughAll,
            double depthMm,
            bool reverse)
        {
            var endCondition = throughAll
                ? (int)swEndConditions_e.swEndCondThroughAll
                : (int)swEndConditions_e.swEndCondBlind;
            var depth = throughAll ? 0.0 : depthMm * MmToM;
            var feature = doc.FeatureManager.FeatureCut4(
                true,
                false,
                reverse,
                endCondition,
                0,
                depth,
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
                false,
                true,
                true,
                false,
                false,
                false,
                (int)swStartConditions_e.swStartSketchPlane,
                0.0,
                false,
                false) as IFeature;
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "圆孔切除失败，请检查孔位、孔径和切除方向。",
                    "FeatureCut4 returned null.",
                    500);
            }

            return feature.Name;
        }

    }
}
