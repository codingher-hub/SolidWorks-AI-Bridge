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
        private static void ValidatePatternFeatureNames(List<string> featureNames)
        {
            if (featureNames == null || featureNames.Count < 1 || featureNames.Count > 20)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "feature_names 必须包含 1 到 20 个特征名。",
                    "feature_names=" + (featureNames == null ? "null" : featureNames.Count.ToString()),
                    400);
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in featureNames)
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "feature_names 中不能有空特征名。",
                        "A feature name is empty.",
                        400);
                }

                if (!seen.Add(name))
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "feature_names 中不能有重复特征名。",
                        "name=" + name,
                        400);
                }
            }
        }

        private static void ValidatePatternCount(int count, string name)
        {
            if (count < 2 || count > 1000)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    name + " 必须是 2 到 1000 之间的整数。",
                    name + "=" + count,
                    400);
            }
        }

        private static void ValidateLinearDirection(IEdge edge, string name)
        {
            var curve = edge == null ? null : edge.GetCurve() as ICurve;
            if (curve == null || !curve.IsLine())
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    name + " 必须是一条直线边。",
                    "The selected edge is not linear.",
                    400);
            }
        }

        private static void SelectPatternFeatures(IModelDoc2 doc, List<string> featureNames)
        {
            var part = (IPartDoc)doc;
            var append = false;

            foreach (var name in featureNames)
            {
                var feature = part.FeatureByName(name) as IFeature;
                if (feature == null)
                {
                    throw new ApiException(
                        ErrorCodes.FeatureNotFound,
                        "没有找到特征，请确认特征名来自当前模型。",
                        "feature_name=" + name,
                        400);
                }

                if (!feature.Select2(append, 4))
                {
                    throw new ApiException(
                        ErrorCodes.SelectionFailed,
                        "选择阵列特征失败，请重新尝试。",
                        "IFeature.Select2 returned false for feature_name=" + name,
                        400);
                }

                append = true;
            }
        }

        private static void SelectDirectionEntity(
            IModelDoc2 doc,
            IEntity entity,
            int mark,
            bool append)
        {
            var selectionManager = doc.SelectionManager as ISelectionMgr;
            var selectData = selectionManager == null ? null : selectionManager.CreateSelectData();
            if (entity == null || selectData == null)
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "无法准备阵列方向选择数据。",
                    "CreateSelectData returned null or entity is null.",
                    400);
            }

            selectData.Mark = mark;
            if (!entity.Select4(append, selectData))
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "选择阵列方向失败，请重新扫描模型后再操作。",
                    "IEntity.Select4 returned false for mark=" + mark,
                    400);
            }
        }
    }
}
