using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        public object InspectFeature(FeatureMutationRequest request)
        {
            var doc = RequireActiveDocument();
            var feature = FindEngineeringFeature(doc, request.feature_name);
            var suppressed = feature.IsSuppressed();
            var definition = feature.GetDefinition();
            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "feature_type", feature.GetTypeName2() },
                { "editable_parameters_snapshot", definition != null },
                { "suppressed", suppressed },
                { "update_stamp", feature.GetUpdateStamp() },
                { "document_title", doc.GetTitle() }
            };
        }

        public object RenameFeature(RenameFeatureRequest request)
        {
            var doc = RequireActiveDocument();
            var feature = FindEngineeringFeature(doc, request.feature_name);
            var target = (request.new_name ?? string.Empty).Trim();
            if (target.Length < 1 || target.Length > 100 || target.IndexOfAny(new[] { '\r', '\n', '\t', '\0' }) >= 0)
            {
                throw EngineeringArgument("new_name 必须是 1 到 100 个字符的单行名称。");
            }

            if (string.Equals(feature.Name, target, StringComparison.Ordinal))
            {
                return BuildRenamedFeatureSummary(feature, target);
            }

            if (EnumerateTopFeatures(doc).Any(item => string.Equals(item.Name, target, StringComparison.Ordinal)))
            {
                throw EngineeringArgument("已有同名特征，请使用新的特征名。");
            }

            try
            {
                feature.Name = target;
                doc.ForceRebuild3(false);
            }
            catch (Exception ex)
            {
                throw new ApiException(ErrorCodes.FeatureMutationFailed, "重命名没有保存成功，请确认旧特征名和模型状态。", ex.Message, 500);
            }

            InvalidateEngineeringCaches();
            doc.ClearSelection2(true);
            return BuildRenamedFeatureSummary(feature, target);
        }

        public object DeleteFeature(FeatureMutationRequest request)
        {
            var doc = RequireActiveDocument();
            var feature = FindEngineeringFeature(doc, request.feature_name);
            if (doc is IAssemblyDoc)
            {
                throw new ApiException(
                    ErrorCodes.FeatureMutationFailed,
                    "为避免破坏装配关系，请只在零件中删除特征；装配体可切换零部件压缩状态。",
                    "DeleteFeature is limited to part and drawing documents.",
                    400);
            }

            var name = feature.Name;
            var originalStamp = doc.GetUpdateStamp();
            try
            {
                doc.ClearSelection2(true);
                if (!feature.Select2(false, 0))
                {
                    throw new InvalidOperationException("IFeature.Select2 returned false.");
                }

                doc.EditDelete();
                if (!doc.EditRebuild3())
                {
                    throw new InvalidOperationException("EditRebuild3 returned false.");
                }
                if (EnumerateTopFeatures(doc).Any(item => string.Equals(item.Name, name, StringComparison.Ordinal)))
                {
                    throw new InvalidOperationException("Feature is still present after EditDelete.");
                }
            }
            catch (Exception ex)
            {
                throw new ApiException(
                    ErrorCodes.FeatureMutationFailed,
                    "无法删除特征，它可能被引用或重新构建失败；请检查模型。",
                    ex.Message,
                    500);
            }
            finally
            {
                doc.ClearSelection2(true);
            }

            InvalidateEngineeringCaches();
            return new Dictionary<string, object>
            {
                { "feature_name", name },
                { "deleted", true },
                { "document_title", doc.GetTitle() },
                { "document_update_stamp_before", originalStamp },
                { "document_update_stamp_after", doc.GetUpdateStamp() }
            };
        }

        public object SetFeatureState(FeatureStateRequest request)
        {
            var doc = RequireActiveDocument();
            if (doc is IAssemblyDoc)
            {
                throw new ApiException(
                    ErrorCodes.UnsupportedDocument,
                    "这里只切换零件特征状态；装配体零部件的显示和压缩请使用装配体工具。",
                    "SetFeatureState does not mutate IComponent2 suppression.",
                    400);
            }

            var feature = FindEngineeringFeature(doc, request.feature_name);
            var original = feature.IsSuppressed();
            var target = request.suppressed
                ? (int)swFeatureSuppressionAction_e.swSuppressFeature
                : (int)swFeatureSuppressionAction_e.swUnSuppressFeature;
            var configOption = string.IsNullOrWhiteSpace(request.configuration)
                ? (int)swInConfigurationOpts_e.swThisConfiguration
                : (int)swInConfigurationOpts_e.swSpecifyConfiguration;
            var specified = string.IsNullOrWhiteSpace(request.configuration)
                ? new object[0]
                : new object[] { request.configuration.Trim() };
            if (specified.Length > 0 && !((doc.GetConfigurationNames() as object[]) ?? new object[0]).OfType<string>().Any(
                name => string.Equals(name, (string)specified[0], StringComparison.Ordinal)))
            {
                throw EngineeringArgument("没有找到指定配置，请先读取零件配置列表。");
            }

            var changed = feature.SetSuppression2(target, configOption, (object)specified);
            if (changed != true)
            {
                throw new ApiException(
                    ErrorCodes.FeatureMutationFailed,
                    "无法切换特征状态，请检查依赖特征或当前配置。",
                    "Feature.SetSuppression2 returned false.",
                    500);
            }

            doc.ForceRebuild3(false);
            InvalidateEngineeringCaches();
            var stateAfter = feature.IsSuppressed();
            if (stateAfter != request.suppressed)
            {
                throw new ApiException(
                    ErrorCodes.FeatureMutationFailed,
                    "SolidWorks 重建后没有采用目标特征状态，请检查依赖。",
                    "Feature.IsSuppressed differs from requested state.",
                    500);
            }

            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "suppressed_before", original },
                { "suppressed", stateAfter },
                { "configuration", specified.Length == 0 ? null : specified[0] }
            };
        }

        private static IFeature FindEngineeringFeature(IModelDoc2 doc, string requestedName)
        {
            var name = (requestedName ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                throw EngineeringArgument("feature_name 不能为空，请从模型特征树读取名称。");
            }

            return EnumerateTopFeatures(doc).FirstOrDefault(item => string.Equals(item.Name, name, StringComparison.Ordinal))
                ?? throw new ApiException(
                    ErrorCodes.FeatureNotFound,
                    "没有找到指定的特征，请先重新读取模型特征树。",
                    "Top-level feature lookup returned no feature for the requested name.",
                    400);
        }

        private static Dictionary<string, object> BuildRenamedFeatureSummary(IFeature feature, string newName)
        {
            if (!string.Equals(feature.Name, newName, StringComparison.Ordinal))
            {
                throw new ApiException(
                    ErrorCodes.FeatureMutationFailed,
                    "SolidWorks 没有采用新的特征名称。",
                    "IFeature.Name differs from the requested name.",
                    500);
            }

            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "feature_type", feature.GetTypeName2() },
                { "renamed", true }
            };
        }
    }
}
