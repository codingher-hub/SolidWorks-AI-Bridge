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
        private static void ValidateLinearPatternRequest(LinearPatternRequest request)
        {
            ValidatePatternFeatureNames(request.feature_names);
            ValidatePatternCount(request.count, "count");
            ValidatePositive(request.spacing_mm, "spacing_mm");
            if (request.count2 < 1)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "count2 必须是大于 0 的整数。",
                    "count2=" + request.count2,
                    400);
            }

            if (request.count2 > 1)
            {
                ValidatePatternCount(request.count2, "count2");
                ValidatePositive(request.spacing2_mm, "spacing2_mm");
                if (request.direction_edge2_id < 1)
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "使用第二方向时，direction_edge2_id 必须是正整数。",
                        "direction_edge2_id=" + request.direction_edge2_id,
                        400);
                }
            }
        }

        private void SelectLinearPatternInputs(
            IModelDoc2 doc,
            LinearPatternRequest request,
            bool hasSecondDirection)
        {
            var edge = GetCachedEdge(doc, request.direction_edge_id);
            ValidateLinearDirection(edge, "direction_edge_id");
            doc.ClearSelection2(true);
            SelectPatternFeatures(doc, request.feature_names);
            SelectDirectionEntity(doc, edge as IEntity, 1, true);
            if (!hasSecondDirection)
            {
                return;
            }

            var edge2 = GetCachedEdge(doc, request.direction_edge2_id);
            ValidateLinearDirection(edge2, "direction_edge2_id");
            SelectDirectionEntity(doc, edge2 as IEntity, 2, true);
        }

        private static IFeature CreateLinearPatternFeature(
            IModelDoc2 doc,
            LinearPatternRequest request,
            bool hasSecondDirection)
        {
            var feature = doc.FeatureManager.FeatureLinearPattern4(
                request.count,
                request.spacing_mm * MmToM,
                hasSecondDirection ? request.count2 : 1,
                hasSecondDirection ? request.spacing2_mm * MmToM : 0.0,
                request.reverse1,
                request.reverse2,
                string.Empty,
                string.Empty,
                false,
                false,
                false,
                false,
                false,
                false,
                false,
                false,
                false,
                false,
                0.0,
                0.0) as IFeature;
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "线性阵列创建失败，请检查特征、方向边、间距和数量。",
                    "FeatureLinearPattern4 returned null.",
                    500);
            }

            return feature;
        }
    }
}
