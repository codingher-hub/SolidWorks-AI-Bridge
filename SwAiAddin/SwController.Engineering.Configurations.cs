using System;
using System.Collections.Generic;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        public object RenameDimension(RenameDimensionRequest request)
        {
            var doc = RequireActiveDocument();
            var name = (request.dimension_name ?? string.Empty).Trim();
            var newName = (request.new_name ?? string.Empty).Trim();
            if (name.Length == 0 || newName.Length == 0)
            {
                throw EngineeringArgument("dimension_name 与 new_name 均不能为空。");
            }

            if (newName.Length > 64 || newName.IndexOfAny(new[] { ' ', '=', '"', '\r', '\n', '\t', '\0' }) >= 0)
            {
                throw EngineeringArgument("new_name 必须是 1 到 64 个字符、不含空格、等号或引号的名称。");
            }

            var model = doc;
            if (!string.IsNullOrWhiteSpace(request.component_name))
            {
                var assembly = doc as IAssemblyDoc;
                if (assembly == null)
                {
                    throw EngineeringArgument("指定 component_name 时当前文档必须是装配体。");
                }

                var component = assembly.GetComponentByName(request.component_name.Trim()) as IComponent2;
                if (component == null)
                {
                    throw EngineeringArgument("没有找到这个零部件，请重新读取装配体组件名称。");
                }

                model = component.GetModelDoc2() as IModelDoc2;
                if (model == null)
                {
                    throw EngineeringArgument("零部件尚未加载，请先还原或解除轻化。");
                }
            }

            IDimension dimension = null;
            foreach (var feature in EnumerateTopFeatures(model))
            {
                var display = feature.GetFirstDisplayDimension() as IDisplayDimension;
                while (display != null)
                {
                    for (var index = 0; index < 100; index++)
                    {
                        var candidate = display.GetDimension2(index);
                        if (candidate == null)
                        {
                            break;
                        }

                        if (string.Equals(candidate.FullName, name, StringComparison.Ordinal))
                        {
                            dimension = candidate;
                            break;
                        }
                    }

                    if (dimension != null)
                    {
                        break;
                    }
                    display = feature.GetNextDisplayDimension(display) as IDisplayDimension;
                }

                if (dimension != null)
                {
                    break;
                }
            }

            if (dimension == null)
            {
                throw new ApiException(ErrorCodes.FeatureNotFound, "没有找到可重命名的尺寸，请先从模型读取尺寸名称。", "IDimension lookup by name failed.", 400);
            }

            var originalName = dimension.FullName ?? dimension.Name;
            if (!string.Equals(originalName, newName, StringComparison.Ordinal))
            {
                try
                {
                    dimension.Name = newName;
                }
                catch (Exception ex)
                {
                    throw new ApiException(ErrorCodes.FeatureMutationFailed, "无法重命名这个尺寸，请检查是否与其它尺寸重名。", ex.Message, 500);
                }
            }

            var stored = dimension.FullName ?? dimension.Name;
            if (!string.Equals(dimension.Name, newName, StringComparison.Ordinal))
            {
                throw new ApiException(ErrorCodes.FeatureMutationFailed, "SolidWorks 没有采用这个尺寸名称，请检查是否已被占用。", "IDimension.Name readback mismatch.", 500);
            }

            return new Dictionary<string, object>
            {
                { "previous_dimension_name", originalName },
                { "dimension_name", dimension.FullName ?? dimension.Name },
                { "short_name", dimension.Name },
                { "component_name", (request.component_name ?? string.Empty).Trim() },
                { "renamed", true },
                { "geometry_changed", false }
            };
        }

        public object InspectConfigurations(EngineeringConfigurationListRequest request)
        {
            var doc = RequireActiveDocument();
            if (doc.GetType() == (int)swDocumentTypes_e.swDocDRAWING)
            {
                throw new ApiException(
                    ErrorCodes.UnsupportedDocument,
                    "工程图没有零件或装配体这样的配置列表，请在零件或装配体中查看。",
                    "InspectConfigurations does not list drawing sheet configurations.",
                    400);
            }

            if (!string.IsNullOrWhiteSpace(request.document_name))
            {
                var named = FindDocument(request.document_name, string.Empty);
                if (named == null)
                {
                    throw new ApiException(ErrorCodes.DocumentNotFound, "没有找到指定文档，请先查看打开的文档列表。", request.document_name, 400);
                }

                doc = named;
                if (doc.GetType() == (int)swDocumentTypes_e.swDocDRAWING)
                {
                    throw new ApiException(
                        ErrorCodes.UnsupportedDocument,
                        "工程图没有零件或装配体这样的配置列表，请在零件或装配体中查看。",
                        "InspectConfigurations does not list drawing sheet configurations.",
                        400);
                }
            }

            var activeConfig = doc.ConfigurationManager == null ? null : doc.ConfigurationManager.ActiveConfiguration as IConfiguration;
            var names = doc.GetConfigurationNames() as object[];
            var result = new List<Dictionary<string, object>>();
            if (names != null)
            {
                foreach (var raw in names)
                {
                    var name = raw as string;
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        continue;
                    }

                    var config = doc.GetConfigurationByName(name) as IConfiguration;
                    var entry = new Dictionary<string, object>
                    {
                        { "name", name },
                        { "active", activeConfig != null && string.Equals(activeConfig.Name, name, StringComparison.Ordinal) },
                        { "comment", config == null ? null : config.Comment },
                        { "alternate_name", config == null ? null : config.AlternateName }
                    };
                    if (request.include_mass_properties)
                    {
                        entry["mass_properties_note"] = "质量属性需要先切换到对应配置；查看当前配置请用 inspect_geometry_properties。";
                    }

                    result.Add(entry);
                }
            }

            return new Dictionary<string, object>
            {
                { "document_title", doc.GetTitle() },
                { "document_path", doc.GetPathName() ?? string.Empty },
                { "active_configuration", activeConfig == null ? null : activeConfig.Name },
                { "configuration_count", result.Count },
                { "configurations", result }
            };
        }

        public object CreateConfiguration(EngineeringConfigurationRequest request)
        {
            var doc = RequirePartDocument();
            var name = ValidateConfigurationName(request.name);
            var existing = doc.GetConfigurationNames() as object[];
            if (existing != null && existing.OfType<string>().Any(item => string.Equals(item, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw EngineeringArgument("同名配置已存在，请改用新名称或先查看配置列表。");
            }

            if (!string.IsNullOrWhiteSpace(request.base_configuration) &&
                (existing == null || !existing.OfType<string>().Any(item => string.Equals(item, request.base_configuration.Trim(), StringComparison.OrdinalIgnoreCase))))
            {
                throw EngineeringArgument("源配置不存在，请先从 inspect_configurations 读取配置名。");
            }

            if (request.comment != null && (request.comment.Length > 400 || request.comment.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0))
            {
                throw EngineeringArgument("comment 最多 400 个字符，不能换行。");
            }

            var originalConfig = doc.ConfigurationManager.ActiveConfiguration as IConfiguration;
            var sourceName = string.IsNullOrWhiteSpace(request.base_configuration)
                ? originalConfig == null ? null : originalConfig.Name
                : request.base_configuration.Trim();
            if (string.IsNullOrWhiteSpace(sourceName))
            {
                throw new ApiException(ErrorCodes.FeatureMutationFailed, "当前零件没有可用的源配置。", "Active configuration unavailable.", 500);
            }

            if (!string.Equals(sourceName, originalConfig == null ? null : originalConfig.Name, StringComparison.Ordinal))
            {
                if (!doc.ShowConfiguration2(sourceName))
                {
                    throw new ApiException(ErrorCodes.InvalidArgument, "无法切换到源配置，请检查配置名称。", "ShowConfiguration2 returned false.", 400);
                }
                doc.EditRebuild3();
            }

            var created = doc.AddConfiguration3(name, request.comment ?? string.Empty, string.Empty, (int)swConfigurationOptions2_e.swConfigOption_DontActivate);
            var config = doc.GetConfigurationByName(name);
            if (created is bool createdFlag && !createdFlag || created is int code && code < 0 || config == null)
            {
                if (!string.Equals(sourceName, originalConfig.Name, StringComparison.Ordinal))
                {
                    doc.ShowConfiguration2(originalConfig.Name);
                }

                throw new ApiException(ErrorCodes.FeatureMutationFailed, "SolidWorks 没有创建配置，请检查名称和当前零件。", "ModelDoc2.AddConfiguration3 did not produce the requested configuration.", 500);
            }

            var activated = false;
            try
            {
                if (request.activate)
                {
                    doc.ShowConfiguration2(name);
                    doc.EditRebuild3();
                    activated = string.Equals(
                        (doc.ConfigurationManager.ActiveConfiguration as IConfiguration).Name,
                        name,
                        StringComparison.Ordinal);
                    if (!activated)
                    {
                        throw new InvalidOperationException("ShowConfiguration2 did not activate the new configuration.");
                    }
                }
                else if (!string.Equals(sourceName, originalConfig.Name, StringComparison.Ordinal))
                {
                    doc.ShowConfiguration2(originalConfig.Name);
                    doc.EditRebuild3();
                }
            }
            catch (Exception ex)
            {
                throw new ApiException(ErrorCodes.FeatureMutationFailed, "配置已创建，但无法回读配置状态；请检查配置列表后决定是否删除。", ex.Message, 500);
            }

            return new Dictionary<string, object>
            {
                { "name", name },
                { "created", true },
                { "base_configuration", sourceName },
                { "active", activated },
                { "comment", request.comment ?? string.Empty },
                { "configuration_count", (doc.GetConfigurationCount()) }
            };
        }

        public object SetActiveConfiguration(EngineeringConfigurationRequest request)
        {
            var doc = RequireActiveDocument();
            var name = ValidateConfigurationName(request.name);
            var active = doc.ConfigurationManager == null ? null : doc.ConfigurationManager.ActiveConfiguration as IConfiguration;
            if (active == null)
            {
                throw new ApiException(ErrorCodes.FeatureMutationFailed, "当前文档没有活动配置。", "ActiveConfiguration is null.", 500);
            }

            if (!doc.ShowConfiguration2(name))
            {
                throw EngineeringArgument("无法切换到目标配置，请检查配置名称和当前文档。");
            }
            var updated = doc.EditRebuild3();
            if (!updated)
            {
                throw new ApiException(ErrorCodes.FeatureMutationFailed, "切换后的配置重建失败，请检查模型。", "EditRebuild3 failed after switching configuration.", 500);
            }

            InvalidateEngineeringCaches();
            return new Dictionary<string, object>
            {
                { "previous_configuration", active.Name },
                { "active_configuration", (doc.ConfigurationManager.ActiveConfiguration as IConfiguration).Name },
                { "document_title", doc.GetTitle() }
            };
        }

        public object DeleteConfiguration(EngineeringConfigurationRequest request)
        {
            var doc = RequirePartDocument();
            var name = ValidateConfigurationName(request.name);
            if (doc.GetConfigurationCount() <= 1)
            {
                throw EngineeringArgument("这是零件的唯一配置，不能删除。");
            }

            var active = doc.ConfigurationManager.ActiveConfiguration as IConfiguration;
            if (active != null && string.Equals(active.Name, name, StringComparison.Ordinal))
            {
                throw EngineeringArgument("不能删除当前活动配置，请先切换到要保留的配置。");
            }

            var config = doc.GetConfigurationByName(name) as IConfiguration;
            if (config == null)
            {
                throw EngineeringArgument("没有找到目标配置，请刷新配置列表后再试。");
            }

            var removed = doc.DeleteConfiguration2(name);
            if (doc.GetConfigurationByName(name) != null)
            {
                throw new ApiException(ErrorCodes.FeatureMutationFailed, "配置删除失败，可能正被引用或该配置不能删除。", "ModelDoc2.DeleteConfiguration2 did not delete configuration.", 500);
            }

            if (!string.IsNullOrEmpty(request.comment))
            {
                var newConfig = doc.GetConfigurationByName(name) as IConfiguration;
                if (newConfig == null)
                {
                    throw EngineeringArgument("没有找到目标配置，请重新读取配置列表。");
                }
                newConfig.Comment = request.comment;
                if (!string.Equals(newConfig.Comment, request.comment, StringComparison.Ordinal))
                {
                    throw new ApiException(ErrorCodes.FeatureMutationFailed, "SolidWorks 没有保存配置备注。", "IConfiguration.Comment readback mismatch.", 500);
                }
            }

            return new Dictionary<string, object>
            {
                { "name", name },
                { "deleted", true },
                { "active_configuration", (doc.ConfigurationManager.ActiveConfiguration as IConfiguration)?.Name }
            };
        }

        private static string ValidateConfigurationName(string value)
        {
            var name = (value ?? string.Empty).Trim();
            if (name.Length < 1 || name.Length > 100 || name.IndexOfAny(new[] { '\r', '\n', '\t', '\0' }) >= 0)
            {
                throw EngineeringArgument("配置名称必须是 1 到 100 个字符的单行文本。");
            }

            return name;
        }
    }
}
