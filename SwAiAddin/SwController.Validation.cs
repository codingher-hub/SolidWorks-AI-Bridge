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
        public object InspectAssemblyConstraints(InspectAssemblyConstraintsRequest request)
        {
            var doc = RequireAssemblyDocument();
            var assembly = doc as IAssemblyDoc;
            if (assembly == null)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "该装配体不支持约束检查。", "IAssemblyDoc unavailable.", 400);
            }
            var components = assembly.GetComponents(true) as object[] ?? new object[0];
            var output = new List<Dictionary<string, object>>();
            var seenMates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<Dictionary<string, object>>();
            var studys = 0;
            var solver = new List<Dictionary<string, object>>();
            if (request.include_components)
            {
                foreach (var item in components)
                {
                    var component = item as IComponent2;
                    if (component == null)
                    {
                        continue;
                    }
                    if (component.IsSuppressed())
                    {
                        output.Add(new Dictionary<string, object>
                        {
                            { "component_name", component.Name2 }, { "suppressed", true },
                            { "fixed", component.IsFixed() },
                            { "constraint_status", "suppressed" }
                        });
                        continue;
                    }
                    var status = component.GetConstrainedStatus();
                    var name = component.Name2;
                    output.Add(new Dictionary<string, object>
                    {
                        { "component_name", name }, { "suppressed", false },
                        { "fixed", component.IsFixed() }, { "constraint_status", ValidationConstraintStatus(status) },
                        { "solver_state", status }
                    });
                    if (status == (int)swConstrainedStatus_e.swOverConstrained ||
                        status == (int)swConstrainedStatus_e.swNoSolution ||
                        status == (int)swConstrainedStatus_e.swInvalidSolution)
                    {
                        errors.Add(new Dictionary<string, object>
                        {
                            { "component_name", name }, { "status", ValidationConstraintStatus(status) },
                            { "solver_state", status }, { "evidence", "SolidWorks component constraint status" }
                        });
                    }
                    if (request.include_mates)
                    {
                        var mates = component.GetMates() as object[];
                        if (mates != null)
                        {
                            foreach (var rawMate in mates)
                            {
                                var mate = rawMate as IMate2;
                                if (mate == null)
                                {
                                    continue;
                                }
                        var key = ((int)rawMate).ToString(CultureInfo.InvariantCulture);
                                if (!seenMates.Add(key))
                                {
                                    continue;
                                }
                                studys++;
                                solver.Add(ValidationDescribeMate(mate, component, assembly));
                            }
                        }
                    }
                }
            }
            return new Dictionary<string, object>
            {
                { "document_title", doc.GetTitle() },
                { "caveat", "约束状态和配合关系仅来自当前配置的 SolidWorks 状态；不等于运动仿真或强度校核。" },
                { "components", output },
                { "mates", solver },
                { "mate_count", studys },
                { "issues", errors },
                { "requires_review", errors.Count > 0 }
            };
        }

        private static string ValidationConstraintStatus(int status)
        {
            return status == (int)swConstrainedStatus_e.swUnknownConstraint ? "unknown"
                : status == (int)swConstrainedStatus_e.swUnderConstrained ? "under_constrained"
                : status == (int)swConstrainedStatus_e.swFullyConstrained ? "fully_constrained"
                : status == (int)swConstrainedStatus_e.swOverConstrained ? "over_constrained"
                : status == (int)swConstrainedStatus_e.swNoSolution ? "no_solution"
                : status == (int)swConstrainedStatus_e.swInvalidSolution ? "invalid_solution"
                : status == (int)swConstrainedStatus_e.swAutosolveOff ? "autosolve_off"
                : "unknown";
        }

        private static Dictionary<string, object> ValidationDescribeMate(IMate2 mate, IComponent2 component, IAssemblyDoc assembly)
        {
            var mateType = mate.Type;
            var entities = new List<Dictionary<string, object>>();
            for (var i = 0; i < mate.GetMateEntityCount(); i++)
            {
                var entity = mate.MateEntity(i);
                if (entity == null)
                {
                    continue;
                }
                var referenceComponent = entity.ReferenceComponent as IComponent2;
                entities.Add(new Dictionary<string, object>
                {
                    { "index", i },
                    { "reference_type", entity.ReferenceType },
                    { "component_name", referenceComponent == null ? null : referenceComponent.Name2 }
                });
            }
            var dimension = mate.DisplayDimension as IDisplayDimension;
            IDimension dim = null;
            ValidationDimensionSummary value = null;
            if (dimension != null)
            {
                dim = dimension.GetDimension2(0);
            }
            if (dim != null)
            {
                value = ValidationDimensionValue(dim);
            }
            return new Dictionary<string, object>
            {
                { "mate_type_code", mateType },
                { "mate_type", ValidationMateType(mateType) },
                { "owner_component", component.Name2 },
                { "mates_on_assembly", entities },
                { "dimension_name", dim == null ? null : dim.Name },
                { "value", value == null ? null : value.Value },
                { "dimension_kind", value == null ? null : value.Kind },
                { "reverse", mate.Flipped },
                { "can_be_flipped", mate.CanBeFlipped },
            };
        }

        private static string ValidationMateType(int type)
        {
            switch (type)
            {
                case 0: return "coincident";
                case 1: return "concentric";
                case 2: return "perpendicular";
                case 3: return "parallel";
                case 4: return "tangent";
                case 5: return "distance";
                case 6: return "angle";
                case 8: return "symmetric";
                case 9: return "cam_follower";
                case 10: return "gear";
                case 11: return "width";
                case 12: return "lock_to_sketch";
                case 13: return "rack_pinion";
                case 15: return "path";
                case 16: return "lock";
                case 17: return "screw";
                case 18: return "linear_coupler";
                case 19: return "universal_joint";
                case 20: return "coordinate";
                case 21: return "slot";
                case 22: return "hinge";
                case 23: return "slider";
                case 24: return "profile_center";
                case 25: return "magnetic";
                default: return "unknown";
            }
        }

        public object InspectDimensions(InspectDimensionsRequest request)
        {
            var doc = RequireActiveDocument();
            var componentName = (request.component_name ?? string.Empty).Trim();
            if (componentName.Length == 0)
            {
                return ValidationDimensionsTable(ValidationDimensionsFromDocument(doc), doc, null);
            }
            var assembly = doc as IAssemblyDoc;
            if (assembly == null)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "按组件查询尺寸需要装配体。", "component_name was supplied for non-assembly.", 400);
            }
            var component = ValidationFindComponent(assembly, componentName);
            var componentDoc = component.GetModelDoc2() as IModelDoc2;
            if (componentDoc == null)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "无法读取零部件的模型，请先还原或解除轻化。", componentName, 400);
            }
            return ValidationDimensionsTable(ValidationDimensionsFromComponent(component, componentDoc), componentDoc, componentName);
        }

        private static List<Dictionary<string, object>> ValidationDimensionsFromDocument(IModelDoc2 doc)
        {
            var result = new List<Dictionary<string, object>>();
            var seen = new HashSet<IDimension>(new ValidationDimensionIdentity(doc));
            var feature = doc.FirstFeature() as IFeature;
            while (feature != null)
            {
                ValidationAddFeatureDimensions(feature, null, result, seen);
                feature = feature.GetNextFeature() as IFeature;
            }
            return result;
        }

        private static List<Dictionary<string, object>> ValidationDimensionsFromComponent(IComponent2 component, IModelDoc2 model)
        {
            var result = new List<Dictionary<string, object>>();
            var seen = new HashSet<IDimension>(new ValidationDimensionIdentity(model));
            var feature = model.FirstFeature() as IFeature;
            while (feature != null)
            {
                ValidationAddFeatureDimensions(feature, component.Name2, result, seen);
                feature = feature.GetNextFeature() as IFeature;
            }
            return result;
        }

        private static void ValidationAddFeatureDimensions(IFeature feature, string componentName, List<Dictionary<string, object>> result, HashSet<IDimension> seen)
        {
            var featureSeen = new HashSet<IDimension>(seen.Comparer);
            var displayDimension = feature.GetFirstDisplayDimension() as IDisplayDimension;
            while (displayDimension != null)
            {
                for (var index = 0; index < 100; index++)
                {
                    var dim = displayDimension.GetDimension2(index);
                    if (dim == null)
                    {
                        break;
                    }
                    if (!featureSeen.Add(dim))
                    {
                        continue;
                    }
                    ValidationDimensionSummary value;
                    try
                    {
                        value = ValidationDimensionValue(dim);
                    }
                    catch (ApiException)
                    {
                        value = new ValidationDimensionSummary(null, "unsupported_units");
                    }
                    result.Add(new Dictionary<string, object>
                    {
                        { "name", dim.FullName },
                        { "short_name", dim.Name },
                        { "feature_name", feature.Name },
                        { "feature_type", feature.GetTypeName2() },
                        { "component_name", componentName },
                        { "value", value.Value },
                        { "dimension_kind", value.Kind },
                        { "read_only", dim.ReadOnly },
                        { "driven", dim.DrivenState != (int)swDimensionDrivenState_e.swDimensionDriving }
                    });
                }
                displayDimension = feature.GetNextDisplayDimension(displayDimension) as IDisplayDimension;
            }
        }

        private sealed class ValidationDimensionIdentity : IEqualityComparer<IDimension>
        {
            private readonly IModelDoc2 model;

            public ValidationDimensionIdentity(IModelDoc2 model)
            {
                this.model = model;
            }

            public bool Equals(IDimension first, IDimension second)
            {
                if (ReferenceEquals(first, second))
                {
                    return true;
                }
                if (first == null || second == null)
                {
                    return false;
                }
                var firstToken = ValidationDimensionToken(first);
                var secondToken = ValidationDimensionToken(second);
                if (firstToken == null || secondToken == null || firstToken.Length == 0 || secondToken.Length == 0)
                {
                    return false;
                }
                return firstToken.SequenceEqual(secondToken);
            }

            public int GetHashCode(IDimension dim)
            {
                var token = ValidationDimensionToken(dim);
                if (token == null || token.Length == 0)
                {
                    return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(dim);
                }
                unchecked
                {
                    var hash = 17;
                    foreach (var value in token)
                    {
                        hash = hash * 31 + value.GetHashCode();
                    }
                    return hash;
                }
            }

            private byte[] ValidationDimensionToken(IDimension dim)
            {
                IModelDocExtension extension = null;
                if (dim == null || model == null)
                {
                    return null;
                }
                extension = model.Extension;
                if (extension == null)
                {
                    return null;
                }
                try
                {
                    return extension.GetPersistReference(dim) as byte[];
                }
                catch (System.Runtime.InteropServices.COMException)
                {
                    return null;
                }
            }
        }

        private static ValidationDimensionSummary ValidationDimensionValue(IDimension dim)
        {
            try
            {
                var system = dim.SystemValue;
                if (dim.GetType() == (int)swDimensionType_e.swRadialDimension ||
                    dim.GetType() == (int)swDimensionType_e.swDiameterDimension)
                {
                    return new ValidationDimensionSummary(ValidationLengthMm(system), "length_mm");
                }
                if (dim.GetType() == (int)swDimensionType_e.swAngularDimension)
                {
                    return new ValidationDimensionSummary(ValidationAngleDeg(system), "angle_deg");
                }
                return new ValidationDimensionSummary(ValidationLengthMm(system), "length_mm");
            }
            catch (Exception ex)
            {
                throw new ApiException(ErrorCodes.InternalError, "读取尺寸失败。", ex.Message, 500);
            }
        }

        private static Dictionary<string, object> ValidationDimensionsTable(List<Dictionary<string, object>> rows, IModelDoc2 doc, string componentName)
        {
            return new Dictionary<string, object>
            {
                { "document_title", doc.GetTitle() },
                { "component_name", componentName },
                { "unit", "dimension_kind 标明长度 mm 或角度 deg" },
                { "dimension_count", rows.Count },
                { "dimensions", rows }
            };
        }

        public object SetDimension(SetDimensionRequest request)
        {
            var doc = RequireActiveDocument();
            var model = doc;
            if (!string.IsNullOrWhiteSpace(request.component_name))
            {
                var assembly = doc as IAssemblyDoc;
                if (assembly == null)
                {
                    throw new ApiException(ErrorCodes.UnsupportedDocument, "指定 component_name 时当前文档必须是装配体。", "Non-assembly received component.", 400);
                }
                var component = ValidationFindComponent(assembly, request.component_name.Trim());
                model = component.GetModelDoc2() as IModelDoc2;
                if (model == null)
                {
                    throw new ApiException(ErrorCodes.UnsupportedDocument, "无法访问组件模型，请先还原该组件。", request.component_name, 400);
                }
            }
            var name = ValidationNonEmpty(request.dimension_name, "dimension_name");
            ValidationFinite(request.value, "value");
            var entry = ValidationFindDimension(model, name);
            var dim = entry.Dimension;
            if (dim.DrivenState != (int)swDimensionDrivenState_e.swDimensionDriving)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "此尺寸由其他参数驱动，不能直接修改。", dim.FullName, 400);
            }
            var kind = ValidationDimensionKind(dim);
            DimensionGuard(request, dim.GetType());
            var status = dim.SetSystemValue3(kind == "angle_deg" ? request.value * DegToRad : request.value * MmToM,
                (int)swSetValueInConfiguration_e.swSetValue_InThisConfiguration, null);
            if (status != (int)swSetValueReturnStatus_e.swSetValue_Successful)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 拒绝写入该尺寸，请检查数值、驱动关系或当前配置。", "SetSystemValue3 status=" + status, 500);
            }
            var stored = ValidationDimensionValue(dim);
            var rebuilt = doc.EditRebuild3();
            if (!rebuilt)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "模型重建失败，请撤销后检查该尺寸。", "EditRebuild3 returned false.", 500);
            }
            InvalidateFaceCache();
            InvalidateAssemblyFaceCache();
            return new Dictionary<string, object>
            {
                { "dimension_name", name },
                { "component_name", (request.component_name ?? string.Empty).Trim() },
                { "value", stored.Value },
                { "dimension_kind", stored.Kind },
                { "write_status", status },
                { "rebuilt", rebuilt },
                { "topology_cache_invalidated", true }
            };
        }

        private static void DimensionGuard(SetDimensionRequest request, int dimensionType)
        {
            ValidationFinite(request.value, "value");
            ValidationNonEmpty(request.dimension_name, "dimension_name");
            var angular = dimensionType == (int)swDimensionType_e.swAngularDimension;
            if (request.value <= 0.0 || (angular && request.value > 360.0))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, angular ? "角度必须在 0 到 360 度之间，不含 0。" : "尺寸值必须大于 0。", "value", 400);
            }
        }

        private static string ValidationDimensionKind(IDimension dim)
        {
            return dim.GetType() == (int)swDimensionType_e.swAngularDimension ? "angle_deg" : "length_mm";
        }

        private static DimensionEntry ValidationFindDimension(IModelDoc2 doc, string name)
        {
            var feature = doc.FirstFeature() as IFeature;
            while (feature != null)
            {
                var display = feature.GetFirstDisplayDimension() as IDisplayDimension;
                while (display != null)
                {
                    for (var index = 0; index < 100; index++)
                    {
                        var dim = display.GetDimension2(index);
                        if (dim == null)
                        {
                            break;
                        }
                        if (string.Equals(dim.FullName, name, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(dim.Name, name, StringComparison.OrdinalIgnoreCase))
                        {
                            return new DimensionEntry { Dimension = dim, Feature = feature };
                        }
                    }
                    display = feature.GetNextDisplayDimension(display) as IDisplayDimension;
                }
                feature = feature.GetNextFeature() as IFeature;
            }
            throw new ApiException(ErrorCodes.InvalidArgument, "找不到这个尺寸，请先查询实际尺寸名。", name, 400);
        }

        private sealed class DimensionEntry
        {
            public IDimension Dimension { get; set; }
            public IFeature Feature { get; set; }
        }

        private sealed class ValidationDimensionSummary
        {
            public ValidationDimensionSummary(double? value, string kind)
            {
                Value = value;
                Kind = kind;
            }

            public double? Value { get; }
            public string Kind { get; }
        }
    }
}
