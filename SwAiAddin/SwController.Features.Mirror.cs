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
        public object MirrorFeatures(MirrorFeaturesRequest request)
        {
            ValidatePatternFeatureNames(request.feature_names);
            if (request.plane_index < 0 || request.plane_index > 2)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "plane_index 只能是 0、1、2。",
                    "plane_index=" + request.plane_index,
                    400);
            }

            var doc = RequirePartDocument();
            SelectDefaultPlane(doc, request.plane_index, 2);
            SelectMirrorFeatures((IPartDoc)doc, request.feature_names);
            var mirror = doc.FeatureManager.InsertMirrorFeature2(
                false,
                request.geometry_pattern,
                request.merge,
                false,
                0) as IFeature;
            if (mirror == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "镜像特征创建失败，请检查镜像面和特征。",
                    "InsertMirrorFeature2 returned null.",
                    500);
            }

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "feature_name", mirror.Name },
                { "feature_names", request.feature_names },
                { "plane_index", request.plane_index },
                { "merge", request.merge },
                { "geometry_pattern", request.geometry_pattern }
            };
        }

        private static void SelectMirrorFeatures(IPartDoc part, List<string> featureNames)
        {
            var append = true;
            foreach (var name in featureNames)
            {
                var feature = part.FeatureByName(name) as IFeature;
                if (feature == null)
                {
                    throw new ApiException(
                        ErrorCodes.FeatureNotFound,
                        "没有找到要镜像的特征，请确认特征名来自当前模型。",
                        "feature_name=" + name,
                        400);
                }

                if (!feature.Select2(append, 1))
                {
                    throw new ApiException(
                        ErrorCodes.SelectionFailed,
                        "选择镜像特征失败。",
                        "IFeature.Select2 returned false for " + name,
                        400);
                }
            }
        }
    }
}
