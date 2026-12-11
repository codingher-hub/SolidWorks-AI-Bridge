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

        public object CreateStandardHolesOnFace(StandardHolesRequest request)
        {
            ValidateStandardHolesRequest(request);
            var settings = ResolveStandardHoleSettings(request);
            var doc = RequirePartDocument();
            var face = GetCachedFace(doc, request.face_id);
            var entity = face as IEntity;
            if (entity == null)
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "目标面无法用于 Hole Wizard。",
                    "Face does not implement IEntity.",
                    400);
            }

            var featureNames = new List<string>();
            foreach (var hole in request.holes)
            {
                featureNames.Add(CreateStandardHoleFeature(doc, entity, hole, settings));
            }

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return BuildStandardHolesResult(request, settings, featureNames);
        }

        private static void ValidateStandardHolesRequest(StandardHolesRequest request)
        {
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

            if (!request.through_all)
            {
                ValidatePositive(request.depth_mm, "depth_mm");
            }

            if (request.hole_diameter_mm < 0.0 ||
                request.counterbore_diameter_mm < 0.0 ||
                request.counterbore_depth_mm < 0.0 ||
                request.head_clearance_mm < 0.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "孔径和沉台尺寸不能小于 0，0 表示使用标准默认值。",
                    "An override value is negative.",
                    400);
            }
        }

        private static string CreateStandardHoleFeature(
            IModelDoc2 doc,
            IEntity entity,
            HoleCenter hole,
            StandardHoleSettings settings)
        {
            SelectHolePosition(doc, entity, hole);
            var feature = doc.FeatureManager.HoleWizard5(
                settings.GenericHoleType,
                settings.StandardIndex,
                settings.FastenerIndex,
                settings.NormalizedSize,
                settings.EndType,
                settings.HoleDiameterMm * MmToM,
                settings.Depth,
                -1.0,
                settings.IsCounterbore ? settings.CounterboreDiameterMm * MmToM : -1.0,
                settings.IsCounterbore ? settings.CounterboreDepthMm * MmToM : -1.0,
                settings.IsCounterbore && settings.HeadClearanceMm > 0.0
                    ? settings.HeadClearanceMm * MmToM
                    : -1.0,
                -1.0,
                -1.0,
                -1.0,
                -1.0,
                -1.0,
                -1.0,
                -1.0,
                -1.0,
                -1.0,
                string.Empty,
                false,
                false,
                false,
                false,
                false,
                false) as IFeature;

            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "标准孔创建失败，请检查标准、螺钉类型、尺寸和位置。",
                    "HoleWizard5 returned null for size=" + settings.NormalizedSize,
                    500);
            }

            return feature.Name;
        }

        private static void SelectHolePosition(IModelDoc2 doc, IEntity entity, HoleCenter hole)
        {
            doc.ClearSelection2(true);
            var selectionManager = doc.SelectionManager as ISelectionMgr;
            var selectData = selectionManager == null
                ? null
                : selectionManager.CreateSelectData();
            if (selectData == null)
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "无法准备 Hole Wizard 的选择数据。",
                    "CreateSelectData returned null.",
                    400);
            }

            selectData.X = hole.x_mm * MmToM;
            selectData.Y = hole.y_mm * MmToM;
            selectData.Z = hole.z_mm * MmToM;
            if (!entity.Select4(false, selectData))
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "选择标准孔位置失败，请重新扫描模型后再操作。",
                    "IEntity.Select4 returned false.",
                    400);
            }
        }

        private static Dictionary<string, object> BuildStandardHolesResult(
            StandardHolesRequest request,
            StandardHoleSettings settings,
            List<string> featureNames)
        {
            return new Dictionary<string, object>
            {
                { "feature_names", featureNames },
                { "feature_count", featureNames.Count },
                { "face_id", request.face_id },
                { "standard", request.standard },
                { "fastener", request.fastener },
                { "size", settings.NormalizedSize },
                { "hole_type", request.hole_type },
                { "hole_diameter_mm", settings.HoleDiameterMm },
                { "counterbore_diameter_mm", settings.CounterboreDiameterMm },
                { "counterbore_depth_mm", settings.CounterboreDepthMm },
                { "through_all", request.through_all },
                { "depth_mm", request.through_all ? 0.0 : request.depth_mm },
                { "hole_count", request.holes.Count },
                { "holes", request.holes },
                { "type", "hole_wizard" }
            };
        }
    }
}
