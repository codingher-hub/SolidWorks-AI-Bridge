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
        public object CutCounterboreHolesOnFace(CounterboreHolesRequest request)
        {
            ValidateCounterboreHolesRequest(request);
            var doc = RequirePartDocument();
            var face = GetCachedFace(doc, request.face_id);
            var planeNormal = face.Normal as double[];
            var planePoint = GetFaceCenter(face, planeNormal);
            var holeFeatureName = CutCirclesOnFaceCore(
                doc,
                face,
                request.holes,
                request.hole_diameter_mm,
                request.through_all,
                request.hole_depth_mm,
                false);

            var counterboreFace = FindMatchingPlanarFace(doc, planeNormal, planePoint);
            if (counterboreFace == null)
            {
                throw new ApiException(
                    ErrorCodes.FaceNotFound,
                    "沉头孔第二步找不到原目标面，请重新扫描模型。",
                    "No planar face matched the original hole face plane.",
                    500);
            }

            var counterboreFeatureName = CutCirclesOnFaceCore(
                doc,
                counterboreFace,
                request.holes,
                request.counterbore_diameter_mm,
                false,
                request.counterbore_depth_mm,
                false);

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return BuildCounterboreResult(request, holeFeatureName, counterboreFeatureName);
        }

        private static Dictionary<string, object> BuildCounterboreResult(
            CounterboreHolesRequest request,
            string holeFeatureName,
            string counterboreFeatureName)
        {
            return new Dictionary<string, object>
            {
                { "hole_feature_name", holeFeatureName },
                { "counterbore_feature_name", counterboreFeatureName },
                { "face_id", request.face_id },
                { "hole_count", request.holes.Count },
                { "hole_diameter_mm", request.hole_diameter_mm },
                { "counterbore_diameter_mm", request.counterbore_diameter_mm },
                { "counterbore_depth_mm", request.counterbore_depth_mm },
                { "through_all", request.through_all },
                { "type", "counterbore" }
            };
        }

        private static void ValidateCounterboreHolesRequest(CounterboreHolesRequest request)
        {
            ValidatePositive(request.hole_diameter_mm, "hole_diameter_mm");
            ValidatePositive(request.counterbore_diameter_mm, "counterbore_diameter_mm");
            ValidatePositive(request.counterbore_depth_mm, "counterbore_depth_mm");
            if (request.counterbore_diameter_mm <= request.hole_diameter_mm)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "counterbore_diameter_mm 必须大于 hole_diameter_mm。",
                    "counterbore_diameter_mm=" + request.counterbore_diameter_mm,
                    400);
            }

            if (!request.through_all)
            {
                ValidatePositive(request.hole_depth_mm, "hole_depth_mm");
            }

            if (request.holes == null || request.holes.Count < 1 || request.holes.Count > 50)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "holes 数量必须在 1 到 50 之间。",
                    "holes=" + (request.holes == null ? "null" : request.holes.Count.ToString()),
                    400);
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

        private static double[] GetFaceCenter(IFace2 face, double[] planeNormal)
        {
            var planeBox = face.GetBox() as double[];
            if (planeNormal == null || planeNormal.Length < 3 ||
                planeBox == null || planeBox.Length < 6)
            {
                throw new ApiException(
                    ErrorCodes.FaceNotFound,
                    "目标面几何信息不完整，请重新扫描面。",
                    "Face normal or bounding box is missing.",
                    400);
            }

            return new[]
            {
                (planeBox[0] + planeBox[3]) / 2.0,
                (planeBox[1] + planeBox[4]) / 2.0,
                (planeBox[2] + planeBox[5]) / 2.0
            };
        }
    }
}
