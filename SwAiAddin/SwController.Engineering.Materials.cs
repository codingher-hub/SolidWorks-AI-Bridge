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
        public object InspectMaterial(MaterialInspectionRequest request)
        {
            var doc = RequirePartDocument();
            var configuration = ResolveEngineeringConfiguration(doc, request.configuration);
            var part = (IPartDoc)doc;
            var database = string.Empty;
            var materialId = part.GetMaterialPropertyName2(configuration, out database) ?? string.Empty;
            var bodyObjects = part.GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            var bodyIds = new List<string>();
            if (bodyObjects != null)
            {
                foreach (var item in bodyObjects)
                {
                    var body = item as IBody2;
                    if (body == null)
                    {
                        continue;
                    }

                    var bodyDatabase = string.Empty;
                    var bodyId = body.GetMaterialPropertyName(configuration, out bodyDatabase) as string ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(bodyId) && !bodyIds.Contains(bodyId))
                    {
                        bodyIds.Add(bodyId);
                    }
                }
            }

            return new Dictionary<string, object>
            {
                { "configuration", configuration },
                { "material_id", materialId },
                { "material_database", database ?? string.Empty },
                { "assigned", !string.IsNullOrWhiteSpace(materialId) },
                { "body_material_ids", bodyIds }
            };
        }

        public object SetMaterial(MaterialRequest request)
        {
            ValidateMaterialRequest(request);
            var doc = RequirePartDocument();
            var configuration = ResolveEngineeringConfiguration(doc, request.configuration);
            var database = NormalizeMaterialDatabase(request.material_database);
            var part = (IPartDoc)doc;
            var before = InspectMaterial(new MaterialInspectionRequest { configuration = configuration });
            if (request.apply_to_all_configurations)
            {
                part.SetMaterialPropertyName(database, request.material_id);
            }
            else
            {
                part.SetMaterialPropertyName2(configuration, database, request.material_id);
            }

            var response = InspectMaterial(new MaterialInspectionRequest { configuration = configuration });
            var afterMaterial = response as Dictionary<string, object>;
            if (afterMaterial == null || !string.Equals(
                afterMaterial["material_id"] as string,
                request.material_id,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "材料没有应用成功，请检查材料库中是否存在该材料。",
                    "PartDoc.GetMaterialPropertyName2 does not match the requested material.",
                    500);
            }

            return new Dictionary<string, object>
            {
                { "configuration", configuration },
                { "material_id", request.material_id },
                { "material_database", database },
                { "applied_to_all_configurations", request.apply_to_all_configurations },
                { "geometry_changed", false },
                { "mass_properties_refreshed", false }
            };
        }

        public object InspectGeometryProperties(GeometryPropertiesRequest request)
        {
            var doc = RequirePartDocument();
            var part = (IPartDoc)doc;
            var explicitDensity = !string.IsNullOrWhiteSpace(request.density_kg_m3);
            var density = ReadEngineeringDensity(request.density_kg_m3, doc);
            doc.ForceRebuild3(false);
            InvalidateEngineeringCaches();
            var materialState = part.GetMaterialPropertyName2(string.Empty, out var materialDatabase) as string;
            if (!explicitDensity && string.IsNullOrWhiteSpace(materialState))
            {
                throw EngineeringArgument("当前模型没有指定材料，请先设置材料，或明确提供 density_kg_m3。");
            }

            var bodies = part.GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            var lines = new List<Dictionary<string, object>>();
            var components = new List<double[]>();
            var totalMass = 0.0;
            var totalMoment = new double[3];
            var faceCount = 0;
            var box = default(double[]);
            if (bodies != null)
            {
                var massProperty = (part as IModelDoc2).Extension.CreateMassProperty2() as IMassProperty2;
                if (!explicitDensity && massProperty == null)
                {
                    throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 无法读取当前配置的材料质量属性，请检查材料或明确提供 density_kg_m3。", "IModelDocExtension.CreateMassProperty2 returned null.", 500);
                }
                if (massProperty != null)
                {
                    massProperty.UseSystemUnits = true;
                    if (!string.IsNullOrWhiteSpace(materialState) && !massProperty.Recalculate())
                    {
                        throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 无法计算当前材料的质量属性，请检查模型或材料库。", "IMassProperty2.Recalculate returned false.", 500);
                    }
                }

                for (var index = 0; index < bodies.Length; index++)
                {
                    var body = bodies[index] as IBody2;
                    if (body == null || !body.Visible)
                    {
                        continue;
                    }

                    var densityForBody = explicitDensity ? density : massProperty.Density;
                    if (!explicitDensity)
                    {
                        if (bodies.Length == 1 && !body.HasMaterialPropertyValues())
                        {
                            densityForBody = massProperty.Density;
                            if (!(densityForBody > 0.0) || double.IsNaN(densityForBody) || double.IsInfinity(densityForBody))
                            {
                                throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 读取的材料密度无效，请检查当前材料或明确提供 density_kg_m3。", "IMassProperty2.Density is not finite and positive.", 500);
                            }
                        }
                        else
                        {
                            var bodyProbe = body.GetMassProperties(1.0) as double[];
                            var sourceMassProbe = body.GetMassProperties(0.0) as double[];
                            if (bodyProbe == null || sourceMassProbe == null || bodyProbe.Length < 6 || sourceMassProbe.Length < 6 ||
                                bodyProbe[3] <= 0.0 || sourceMassProbe[5] <= 0.0 || Math.Abs(bodyProbe[3] - sourceMassProbe[3]) > 1e-12)
                            {
                                throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 无法读取分实体材料密度，请检查实体材料或明确提供 density_kg_m3。", "Body material probe did not produce a finite positive density.", 500);
                            }
                            densityForBody = sourceMassProbe[5] / sourceMassProbe[3];
                            if ((densityForBody < MToMm || densityForBody > 100000.0) || double.IsNaN(densityForBody) || double.IsInfinity(densityForBody))
                            {
                                throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 返回的分实体材料密度异常，请检查实体材料或明确提供 density_kg_m3。", "Body material density was outside 1 to 100000 kg/m^3.", 500);
                            }
                        }
                    }

                    var properties = body.GetMassProperties(densityForBody) as double[];
                    if (properties == null || properties.Length < 6)
                    {
                        throw new ApiException(
                            ErrorCodes.FeatureCreateFailed,
                            "SolidWorks 无法读取该实体的质量属性，请检查模型是否有效。",
                            "IBody2.GetMassProperties returned an incomplete array.",
                            500);
                    }

                    if ((properties[5] <= 0.0 || properties[6] < 0.0 || properties[7] < 0.0 || properties[8] < 0.0) && properties[3] > 0.0)
                    {
                        throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 返回的材料质量或惯性异常，请检查当前材料或明确提供 density_kg_m3。", "Chosen density did not produce positive mass and non-negative diagonal moments.", 500);
                    }

                    var bodyBox = body.GetBodyBox() as double[];
                    box = bodyBox == null || bodyBox.Length < 6 ? box : MergeBox(box, bodyBox);
                    var faces = body.GetFaces() as object[];
                    faceCount += faces == null ? 0 : faces.Length;
                    if (properties.Take(12).Any(value => double.IsNaN(value) || double.IsInfinity(value)) || properties[3] < 0.0 || properties[4] < 0.0 || properties[5] < 0.0)
                    {
                        throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 返回的实体质量属性不是有效数值。", "IBody2.GetMassProperties returned invalid volume, area, mass, or center.", 500);
                    }

                    totalMass += properties[5];
                    for (var axis = 0; axis < 3; axis++)
                    {
                        totalMoment[axis] += properties[5] * properties[axis];
                    }
                    components.Add(properties);
                    lines.Add(new Dictionary<string, object>
                    {
                        { "body_id", index + 1 },
                        { "density_kg_m3", explicitDensity ? Round(densityForBody) : densityForBody },
                        { "density_source", explicitDensity ? "explicit_request" : "solidworks_material" },
                        { "volume_mm3", Round(properties[3] * 1000000000.0) },
                        { "surface_area_mm2", Round(properties[4] * M2ToMm2) },
                        { "mass_kg", Round(properties[5]) },
                        { "centroid_global_mm", ConvertPropertiesVector(properties, 0) },
                        { "inertia_reference", "center_of_mass_global_axes" },
                        { "center_mass_inertia_kg_mm2", ConvertPropertiesInertia(properties) }
                    });
                }
            }

            if (components.Count == 0 || totalMass <= 0.0)
            {
                throw EngineeringArgument("当前零件没有可见实体或没有正质量；不能读取实体质量属性。");
            }

            var centroid = new[] { totalMoment[0] / totalMass, totalMoment[1] / totalMass, totalMoment[2] / totalMass };
            var tensor = new double[9];
            foreach (var properties in components)
            {
                var dx = properties[0] - centroid[0];
                var dy = properties[1] - centroid[1];
                var dz = properties[2] - centroid[2];
                var shift = properties[5];
                tensor[0] += properties[6] + shift * (dy * dy + dz * dz);
                tensor[4] += properties[7] + shift * (dx * dx + dz * dz);
                tensor[8] += properties[8] + shift * (dx * dx + dy * dy);
                tensor[1] += properties[9] - shift * dx * dy;
                tensor[2] += properties[11] - shift * dx * dz;
                tensor[5] += properties[10] - shift * dy * dz;
            }

            var symmetryError = Math.Max(Math.Max(Math.Abs(tensor[1] - tensor[3]), Math.Abs(tensor[2] - tensor[6])), Math.Abs(tensor[5] - tensor[7]));
            var symmetryScale = Math.Max(1.0, tensor.Max(Math.Abs));
            if (symmetryError > 1.0e-8 * symmetryScale || tensor[0] < -1.0e-8 * symmetryScale || tensor[4] < -1.0e-8 * symmetryScale || tensor[8] < -1.0e-8 * symmetryScale)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 返回的惯性张量不满足物理对称性，请检查实体质量属性。", "Aggregated inertia tensor failed symmetry or positive-diagonal validation.", 500);
            }

            var volume = components.Sum(item => item[3]);
            var area = components.Sum(item => item[4]);
            return new Dictionary<string, object>
            {
                { "document_title", doc.GetTitle() },
                { "material_id", materialState ?? string.Empty },
                { "material_database", materialDatabase ?? string.Empty },
                { "density_kg_m3", explicitDensity ? density : Math.Round(density, 3) },
                { "density_source", explicitDensity ? "explicit_request" : "solidworks_material" },
                { "density_scope", explicitDensity ? "calculation_only; document material unchanged" : "document_material" },
                { "body_count", lines.Count },
                { "face_count", faceCount },
                { "total_volume_mm3", Round(volume * 1000000000.0) },
                { "surface_area_mm2", Round(area * M2ToMm2) },
                { "mass_kg", Round(totalMass) },
                { "centroid_global_mm", new[] { Round(centroid[0] * MToMm), Round(centroid[1] * MToMm), Round(centroid[2] * MToMm) } },
                { "inertia_reference", "center_of_mass_global_axes" },
                { "center_mass_inertia_kg_mm2", ConvertInertiaMatrix(tensor) },
                { "inertia_aggregation", "parallel_axis_from_visible_bodies" },
                { "bounding_box_min_mm", box == null ? null : new[] { Round(box[0] * MToMm), Round(box[1] * MToMm), Round(box[2] * MToMm) } },
                { "bounding_box_max_mm", box == null ? null : new[] { Round(box[3] * MToMm), Round(box[4] * MToMm), Round(box[5] * MToMm) } },
                { "coordinate_system", "global_mm" },
                { "bodies", lines }
            };
        }

        private static double[] ConvertPropertiesVector(double[] properties, int start)
        {
            if (properties == null || properties.Length < start + 3)
            {
                return null;
            }

            return new[] { Round(properties[start] * MToMm), Round(properties[start + 1] * MToMm), Round(properties[start + 2] * MToMm) };
        }

        private static Dictionary<string, object> ConvertPropertiesInertia(double[] properties)
        {
            if (properties == null || properties.Length < 12)
            {
                return null;
            }

            return ConvertInertiaMatrix(new[] {
                properties[6], properties[9], properties[10],
                properties[9], properties[7], properties[11],
                properties[10], properties[11], properties[8]
            });
        }

        private static Dictionary<string, object> ConvertInertiaMatrix(double[] tensor)
        {
            if (tensor == null || tensor.Length != 9 || tensor.Any(value => double.IsNaN(value) || double.IsInfinity(value)))
            {
                return null;
            }

            var factor = MToMm * MToMm;
            return new Dictionary<string, object>
            {
                { "xx", Round(tensor[0] * factor) },
                { "yy", Round(tensor[4] * factor) },
                { "zz", Round(tensor[8] * factor) },
                { "xy", Round(tensor[1] * factor) },
                { "zx", Round(tensor[2] * factor) },
                { "yz", Round(tensor[5] * factor) }
            };
        }

        private static void ValidateMaterialRequest(MaterialRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.material_id))
            {
                throw EngineeringArgument("材料标识不能为空，请填写 SolidWorks 材料库中的材料标识。");
            }

            if (request.material_id.Length > 160 || request.material_id.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
            {
                throw EngineeringArgument("材料标识格式无效，请填写材料库中显示的材料名称。");
            }

            if (request.material_database.Length > 256 || request.material_database.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
            {
                throw EngineeringArgument("材料库名称格式无效。");
            }
        }

        private static string NormalizeMaterialDatabase(string database)
        {
            var normalized = (database ?? string.Empty).Trim();
            return string.IsNullOrEmpty(normalized) ? "solidworks materials.sldmat" : normalized;
        }

        private static string ResolveEngineeringConfiguration(IModelDoc2 doc, string requested)
        {
            var names = doc.GetConfigurationNames() as object[];
            var options = new List<string>();
            if (names != null)
            {
                options.AddRange(names.OfType<string>());
            }

            var target = (requested ?? string.Empty).Trim();
            if (target.Length == 0)
            {
                var config = doc.ConfigurationManager.ActiveConfiguration as IConfiguration;
                if (config == null)
                {
                    throw new ApiException(ErrorCodes.InternalError, "当前零件没有活动配置。", "ActiveConfiguration is null.", 500);
                }

                return config.Name;
            }

            var found = options.FirstOrDefault(item => string.Equals(item, target, StringComparison.OrdinalIgnoreCase));
            if (found == null)
            {
                throw EngineeringArgument("没有找到指定的配置，请先重新读取模型配置。");
            }

            return found;
        }

        private static double ReadEngineeringDensity(string requested, IModelDoc2 doc)
        {
            double value;
            if (!string.IsNullOrWhiteSpace(requested))
            {
                if (!double.TryParse(requested.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                    double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0 || value > 100000.0)
                {
                    throw EngineeringArgument("density_kg_m3 必须是 0 到 100000 之间的有限密度，单位为 kg/m³。");
                }

                return value;
            }

            var materialDatabase = string.Empty;
            var material = ((IPartDoc)doc).GetMaterialPropertyName2(string.Empty, out materialDatabase) as string;
            if (string.IsNullOrWhiteSpace(material))
            {
                throw EngineeringArgument("当前模型没有指定材料，请先设置材料，或明确提供 density_kg_m3。");
            }

            var properties = doc.GetMassProperties() as double[];
            var body = ((IPartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            if (properties == null || properties.Length < 6 || properties[3] <= 0.0 || body == null || body.Length == 0)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "SolidWorks 无法从当前材料读取质量属性，请检查模型和材料库，或明确提供 density_kg_m3。",
                    "ModelDoc2.GetMassProperties did not provide a usable mass/volume.",
                    500);
            }

            return properties[5] / properties[3];
        }

        private static ApiException EngineeringArgument(string message)
        {
            return new ApiException(ErrorCodes.InvalidArgument, message, "Engineering parameter validation failed.", 400);
        }

        private static ApiException EngineeringReferenceError(string message)
        {
            return new ApiException(ErrorCodes.ReferenceNotFound, message, "Reference geometry or frame was not found.", 400);
        }

        private static IEntity DocFace(IFace2 face)
        {
            return face as IEntity;
        }

        private void InvalidateEngineeringCaches()
        {
            InvalidateFaceCache();
            InvalidateEdgeCache();
            InvalidateAssemblyFaceCache();
        }
    }
}
