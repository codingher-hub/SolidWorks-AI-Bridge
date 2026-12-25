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
        public object EditAssemblyMate(EditAssemblyMateRequest request)
        {
            var doc = RequireAssemblyDocument();
            var assembly = (IAssemblyDoc)doc;
            ValidateFinite(request.distance_mm, "distance_mm");
            ValidateFinite(request.angle_deg, "angle_deg");
            if (request.distance_mm < 0.0)
            {
                throw EngineeringArgument("distance_mm 不能小于 0。");
            }

            if (request.angle_deg < 0.0 || request.angle_deg > 360.0)
            {
                throw EngineeringArgument("angle_deg 必须在 0 到 360 度之间。");
            }

            var match = FindAssemblyMate(assembly, request.mate_name);
            var mate = match.Mate;
            var mateFeature = match.Feature;
            var mateType = mate.Type;
            var kind = MateKind(mateType);
            if (kind == null)
            {
                throw EngineeringArgument("该配合类型不支持直接修改方向和距离。当前支持重合、同心、垂直、平行、距离和角度配合。");
            }

            if (mateType == (int)swMateType_e.swMateDISTANCE && request.distance_mm <= 0.0)
            {
                if (request.distance_mm != 0.0)
                {
                    throw EngineeringArgument("distance_mm 不能为负，请填写配合距离。");
                }
            }

            if (mateType == (int)swMateType_e.swMateANGLE && request.angle_deg <= 0.0)
            {
                if (request.angle_deg != 0.0)
                {
                    throw EngineeringArgument("angle_deg 不能为负，请填写配合角度。");
                }
            }

            if (mateFeature.IsSuppressed())
            {
                throw EngineeringArgument("当前配合被压缩，请先恢复配合。");
            }

            if (request.distance_mm != 0.0 && mateType != (int)swMateType_e.swMateDISTANCE)
            {
                throw EngineeringArgument("只有距离配合可以使用 distance_mm。");
            }

            if (request.angle_deg != 0.0 && mateType != (int)swMateType_e.swMateANGLE)
            {
                throw EngineeringArgument("只有角度配合可以使用 angle_deg。");
            }

            if (mateType == (int)swMateType_e.swMateDISTANCE && request.distance_mm == 0.0 ||
                mateType == (int)swMateType_e.swMateANGLE && request.angle_deg == 0.0)
            {
                throw EngineeringArgument("修改距离或角度时请提供大于 0 的新参数。");
            }

            object definition = null;
            var definitionChanged = false;
            var beforeDefinition = mateFeature.GetDefinition();
            if (beforeDefinition != null && request.set_flip.HasValue)
            {
                throw EngineeringArgument("当前配合定义不支持直接翻转；请先不传 set_flip，仅修改数值。");
            }

            if (mateType == (int)swMateType_e.swMateDISTANCE)
            {
                var typed = beforeDefinition as IDistanceMateFeatureData;
                if (typed == null)
                {
                    throw new ApiException(ErrorCodes.FeatureMutationFailed, "无法读取距离配合定义。", "IMate2 definition is not IDistanceMateFeatureData.", 500);
                }
                typed.Distance = request.distance_mm * MmToM;
                definition = typed;
                definitionChanged = true;
            }
            else if (mateType == (int)swMateType_e.swMateANGLE)
            {
                var typed = beforeDefinition as IAngleMateFeatureData;
                if (typed == null)
                {
                    throw new ApiException(ErrorCodes.FeatureMutationFailed, "无法读取角度配合定义。", "IMate2 definition is not IAngleMateFeatureData.", 500);
                }
                typed.Angle = request.angle_deg * DegToRad;
                definition = typed;
                definitionChanged = true;
            }

            if (definitionChanged && !mateFeature.ModifyDefinition(definition, doc, null))
            {
                throw new ApiException(ErrorCodes.FeatureMutationFailed, "SolidWorks 拒绝了配合参数修改，请确认数值不违反其他约束。", "IFeature.ModifyDefinition returned false.", 500);
            }

            if (!doc.EditRebuild3())
            {
                throw new ApiException(ErrorCodes.FeatureMutationFailed, "修改后的装配体无法重新求解，请撤销并检查配合。", "EditRebuild3 returned false after mate edit.", 500);
            }

            InvalidateEngineeringCaches();
            var verified = FindAssemblyMate(assembly, request.mate_name);
            var response = new Dictionary<string, object>
            {
                { "mate_name", verified.Feature.Name },
                { "mate_type", kind },
                { "flipped", verified.Mate.Flipped },
                { "rebuilt", true },
                { "topology_cache_invalidated", true },
                { "changed", definitionChanged }
            };
            var dim = verified.Mate.DisplayDimension == null ? null : verified.Mate.DisplayDimension.GetDimension2(0);
            response["parameter_mm"] = mateType == (int)swMateType_e.swMateDISTANCE && dim != null
                ? (object)Round(dim.SystemValue * MToMm)
                : null;
            response["parameter_deg"] = mateType == (int)swMateType_e.swMateANGLE && dim != null
                ? (object)Round(dim.SystemValue / DegToRad)
                : null;
            if (mateType == (int)swMateType_e.swMateDISTANCE && verified.Feature.GetDefinition() is IDistanceMateFeatureData distance)
            {
                response["parameter_mm"] = Round(distance.Distance * MToMm);
            }
            if (mateType == (int)swMateType_e.swMateANGLE && verified.Feature.GetDefinition() is IAngleMateFeatureData angle)
            {
                response["parameter_deg"] = Round(angle.Angle / DegToRad);
            }

            return response;
        }

        public object InspectAssemblyMates()
        {
            var doc = RequireAssemblyDocument();
            var assembly = (IAssemblyDoc)doc;
            var components = assembly.GetComponents(true) as object[] ?? new object[0];
            var mates = new List<Dictionary<string, object>>();
            var seen = new HashSet<int>();
            foreach (var item in components)
            {
                var component = item as IComponent2;
                var references = component == null ? null : component.GetMates() as object[];
                if (references == null)
                {
                    continue;
                }

                foreach (var reference in references)
                {
                    var mate = reference as IMate2;
                    var feature = reference as IFeature;
                    if (mate == null || feature == null || !seen.Add(feature.GetID()))
                    {
                        continue;
                    }

                    var kind = MateKind(mate.Type);
                    var entry = new Dictionary<string, object>
                    {
                        { "mate_name", feature.Name },
                        { "mate_type", kind ?? "advanced_or_unsupported" },
                        { "mate_type_code", mate.Type },
                        { "supported_for_basic_edit", kind != null },
                        { "suppressed", feature.IsSuppressed() },
                        { "flipped", mate.Flipped },
                        { "alignment_code", mate.Alignment }
                    };
                    var dimension = mate.DisplayDimension == null ? null : mate.DisplayDimension.GetDimension2(0);
                    if (dimension != null && (mate.Type == (int)swMateType_e.swMateDISTANCE || mate.Type == (int)swMateType_e.swMateANGLE))
                    {
                        entry["dimension_name"] = dimension.FullName;
                        entry["dimension_value"] = mate.Type == (int)swMateType_e.swMateDISTANCE
                            ? Round(dimension.SystemValue * MToMm)
                            : Round(dimension.SystemValue / DegToRad);
                        entry["unit"] = mate.Type == (int)swMateType_e.swMateDISTANCE ? "mm" : "deg";
                    }

                    mates.Add(entry);
                }
            }

            return new Dictionary<string, object>
            {
                { "document_title", doc.GetTitle() },
                { "mate_count", mates.Count },
                { "mates", mates }
            };
        }

        private sealed class AppliedMate
        {
            public IMate2 Mate { get; set; }
            public IFeature Feature { get; set; }
        }

        private static AppliedMate FindAssemblyMate(IAssemblyDoc assembly, string requestedName)
        {
            var name = (requestedName ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                throw EngineeringArgument("mate_name 不能为空，请先读取装配体配合列表。");
            }

            var components = assembly.GetComponents(true) as object[];
            if (components != null)
            {
                foreach (var item in components)
                {
                    var component = item as IComponent2;
                    var mates = component == null ? null : component.GetMates() as object[];
                    if (mates == null)
                    {
                        continue;
                    }

                    foreach (var raw in mates)
                    {
                        var mate = raw as IMate2;
                        var feature = raw as IFeature;
                        if (mate != null && feature != null && string.Equals(feature.Name, name, StringComparison.Ordinal))
                        {
                            return new AppliedMate { Mate = mate, Feature = feature };
                        }
                    }
                }
            }

            throw new ApiException(ErrorCodes.FeatureNotFound, "没有找到这个配合，请先读取装配约束并使用当前返回的 mate_name。", "No IMate2 with the requested feature name.", 400);
        }

        private static string MateKind(int code)
        {
            if (code == (int)swMateType_e.swMateCOINCIDENT) return "coincident";
            if (code == (int)swMateType_e.swMateCONCENTRIC) return "concentric";
            if (code == (int)swMateType_e.swMatePERPENDICULAR) return "perpendicular";
            if (code == (int)swMateType_e.swMatePARALLEL) return "parallel";
            if (code == (int)swMateType_e.swMateDISTANCE) return "distance";
            if (code == (int)swMateType_e.swMateANGLE) return "angle";
            return null;
        }

    }
}
