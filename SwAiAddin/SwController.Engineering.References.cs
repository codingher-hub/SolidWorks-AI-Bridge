using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        public object InspectCoordinateSystems(InspectCoordinateSystemsRequest request)
        {
            var doc = RequireActiveDocument();
            var coordinateName = NormalizeCoordinateName(request.coordinate_system);
            var named = coordinateName.Length > 0 ? GetCoordinateTransform(doc, coordinateName) : null;
            if (coordinateName.Length > 0 && named == null)
            {
                throw EngineeringReferenceError("没有找到坐标系，请先重新查看坐标系列表。");
            }

            var frames = new List<Dictionary<string, object>>();
            var activeFrame = named == null
                ? DefaultEngineeringFrame(doc)
                : FrameFromTransform(doc, named, coordinateName);
            if (coordinateName.Length == 0)
            {
                frames.Add(activeFrame);
            }

            foreach (var feature in EnumerateTopFeatures(doc))
            {
                var isCoordinateSystem = string.Equals(feature.GetTypeName2(), "CoordinateSystem", StringComparison.Ordinal);
                var isSketch = string.Equals(feature.GetTypeName2(), "ProfileFeature", StringComparison.Ordinal);
                if (!isCoordinateSystem && !isSketch)
                {
                    continue;
                }

                var transform = null as IMathTransform;
                if (isCoordinateSystem)
                {
                    var definition = feature.GetDefinition() as ICoordinateSystemFeatureData;
                    if (definition == null)
                    {
                        continue;
                    }

                    transform = definition.Transform;
                }
                else
                {
                    ISketch sketch;
                    try
                    {
                        sketch = feature.GetSpecificFeature2() as ISketch;
                    }
                    catch
                    {
                        continue;
                    }

                    transform = sketch == null ? null : sketch.ModelToSketchTransform as IMathTransform;
                }

                if (transform == null)
                {
                    continue;
                }

                var frame = FrameFromTransform(doc, transform, feature.Name);
                frame["kind"] = isCoordinateSystem ? "custom" : "sketch_local";
                frame["feature_name"] = feature.Name;
                frame["reference_key"] = "feature:" + feature.Name + ":id=" + feature.GetID();
                frames.Add(frame);
            }

            return new Dictionary<string, object>
            {
                { "coordinate_system", coordinateName.Length == 0 ? "global" : coordinateName },
                { "active", activeFrame },
                { "frames", frames }
            };
        }

        public object CreateReferencePlane(CreateReferencePlaneRequest request)
        {
            var kind = NormalizeEngineeringToken(request.kind, "kind");
            if (kind != "offset" && kind != "axis" && kind != "angles")
            {
                throw EngineeringArgument("kind 只支持 offset、axis 或 angles。");
            }

            if (kind == "axis")
            {
                ValidateFinite(request.angle_deg, "angle_deg");
                if (request.angle_deg == 0.0 || request.angle_deg >= 180.0)
                {
                    throw EngineeringArgument("angle_deg 必须大于 0 且小于 180。");
                }
            }
            else
            {
                ValidateFinite(request.offset_mm, "offset_mm");
                if ((kind == "offset" || kind == "angles") && request.offset_mm == 0.0)
                {
                    throw EngineeringArgument("offset_mm 不能为 0，请填写需要偏移的毫米距离。");
                }
            }

            var doc = RequirePartDocument();
            doc.ClearSelection2(true);
            var count = 0;
            var target = null as IFeature;
            foreach (var feature in EnumerateTopFeatures(doc))
            {
                if (string.Equals(feature.GetTypeName2(), "RefPlane", StringComparison.Ordinal))
                {
                    if (count == request.base_plane_index)
                    {
                        target = feature;
                        break;
                    }

                    count++;
                }
            }

            if (target == null || request.base_plane_index < 0)
            {
                throw new ApiException(ErrorCodes.PlaneNotFound, "没有找到指定的基准面，请重新读取默认基准面。", "Cannot locate reference plane.", 400);
            }

            if (!target.Select2(false, 0))
            {
                throw new ApiException(ErrorCodes.SelectionFailed, "无法选择基准面，请检查当前文档。", "IFeature.Select2 failed.", 400);
            }

            try
            {
                if (kind == "offset")
                {
                    doc.CreatePlaneAtOffset3(request.offset_mm * MmToM, request.reverse, true);
                }
                else if (kind == "axis")
                {
                    doc.CreatePlaneAtAngle3(request.angle_deg * DegToRad, false, true);
                }
                else
                {
                    throw EngineeringArgument("angles 需要同时提供选中参考轴的接口，当前独立请求不支持；请改用 offset 或 axis。");
                }
            }
            catch (ApiException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "基准面创建失败，请检查参考对象和尺寸。", ex.Message, 500);
            }

            InvalidateEngineeringCaches();
            return CompletedEngineeringFeature(doc, "RefPlane", "plane");
        }

        public object CreateReferenceAxis(CreateReferenceAxisRequest request)
        {
            var doc = RequirePartDocument();
            var edgeIds = request.edge_ids ?? new List<int>();
            if (request.face_id < 0 || request.face_id > 0 && edgeIds.Count > 0 || request.face_id == 0 && edgeIds.Count != 1 && edgeIds.Count != 2 || edgeIds.Any(id => id <= 0))
            {
                throw EngineeringArgument("创建基准轴需要在 face_id 指定一个圆柱面，或为直线边提供 1~2 个 edge_ids。");
            }

            var expectedAxisCount = EnumerateTopFeatures(doc).Count(item => item.GetTypeName2() == "RefAxis");
            doc.ClearSelection2(true);
            if (request.face_id > 0)
            {
                var face = GetCachedFace(doc, request.face_id);
                DocFace(face).Select4(false, null);
                if (!doc.InsertAxis2(true))
                {
                    throw new ApiException(ErrorCodes.FeatureCreateFailed, "无法从所选圆柱面创建基准轴，请重新扫描面。", "FeatureManager.InsertAxis2 returned false for cylindrical face.", 500);
                }

                InvalidateEngineeringCaches();
                doc.ClearSelection2(true);
                return CompletedEngineeringFeature(doc, "RefAxis", "axis");
            }

            IEdge first = null;
            IEdge second = null;
            if (edgeIds.Count > 0)
            {
                first = GetCachedEdge(doc, edgeIds[0]);
                if (edgeIds.Count > 1)
                {
                    second = GetCachedEdge(doc, edgeIds[1]);
                }
            }

            if (first != null && second == null)
            {
                (first as IEntity).Select4(false, null);
            }
            else if (first != null && second != null)
            {
                (first as IEntity).Select4(false, null);
                (second as IEntity).Select4(true, null);
            }

            if (first != null && second == null && request.face_id == 0)
            {
                var direction = first.GetCurve() as ICurve;
                if (direction == null || direction.GetLength3(0.0, 0.0) < 1.0e-12)
                {
                    throw EngineeringArgument("单条边不能是零长度边，请重新扫描模型边线。");
                }
            }

            bool status;
            try
            {
                status = doc.InsertAxis2(true);
            }
            catch (Exception ex)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "基准轴创建失败，请重新扫描边或选择参考对象。", ex.Message, 500);
            }

            if (!status)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "基准轴创建失败，请检查所选直线边是否有效。", "FeatureManager.InsertAxis2 returned false.", 500);
            }

            if (EnumerateTopFeatures(doc).Count(item => item.GetTypeName2() == "RefAxis") <= expectedAxisCount)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 没有新增基准轴，请检查所选参考对象。", "No new RefAxis appeared after InsertAxis2.", 500);
            }

            InvalidateEngineeringCaches();
            doc.ClearSelection2(true);
            return CompletedEngineeringFeature(doc, "RefAxis", "axis");
        }

        public object CreateReferencePoint(CreateReferencePointRequest request)
        {
            var doc = RequirePartDocument();
            var requested = NormalizeEngineeringToken(request.kind, "kind");
            if (requested != "center_of_mass" && requested != "origin")
            {
                throw EngineeringArgument("kind 只支持 center_of_mass 或 origin。质心参考点取当前实际质量属性，原点参考点为模型默认原点。");
            }

            doc.ClearSelection2(true);
            IFeature feature = null;
            try
            {
                feature = requested == "center_of_mass"
                    ? doc.FeatureManager.InsertCenterOfMassReferencePoint()
                    : CreatePointAtSketchOrigin(doc);
            }
            catch (Exception ex)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "参考点创建失败，请检查模型是否存在实体或原点。", ex.Message, 500);
            }

            return feature == null
                ? CompletedEngineeringFeature(doc, "RefPoint", "point")
                : CompletedFeature(doc, feature, "point");
        }

        public object CreateCoordinateSystem(CreateCoordinateSystemRequest request)
        {
            ValidateFinite(request.origin_x_mm, "origin_x_mm");
            ValidateFinite(request.origin_y_mm, "origin_y_mm");
            ValidateFinite(request.origin_z_mm, "origin_z_mm");
            var xAxis = request.x_axis ?? new List<double> { 1.0, 0.0, 0.0 };
            if (request.reverse_x)
            {
                xAxis = xAxis.Select(value => -value).ToList();
            }
            if (xAxis.Count != 3 || xAxis.Any(value => double.IsNaN(value) || double.IsInfinity(value)))
            {
                throw EngineeringArgument("x_axis 必须包含三个有限的全局无量纲方向分量。");
            }

            var doc = RequirePartDocument();
            doc.ClearSelection2(true);

            var length = Math.Sqrt(xAxis[0] * xAxis[0] + xAxis[1] * xAxis[1] + xAxis[2] * xAxis[2]);
            if (length < 1.0e-6)
            {
                throw EngineeringArgument("x_axis 方向不能为零向量。");
            }

            var direction = new[] { xAxis[0] / length, xAxis[1] / length, xAxis[2] / length };
            IFeature feature = null;
            try
            {
                feature = doc.FeatureManager.CreateCoordinateSystemUsingNumericalValues(
                    true,
                    request.origin_x_mm * MmToM,
                    request.origin_y_mm * MmToM,
                    request.origin_z_mm * MmToM,
                    true,
                    direction[0],
                    direction[1],
                    direction[2]);
                if (feature == null)
                {
                    feature = doc.FeatureManager.CreateCoordinateSystemUsingNumericalValues(
                        true,
                        request.origin_x_mm * MmToM,
                        request.origin_y_mm * MmToM,
                        request.origin_z_mm * MmToM,
                        false, 0.0, 0.0, 0.0);
                }
            }
            catch (Exception ex)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "坐标系创建失败，请检查方向和原点。", ex.Message, 500);
            }

            if (feature == null)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "SolidWorks 没有创建坐标系，请检查模型与位置。", "CreateCoordinateSystemUsingNumericalValues returned null.", 500);
            }

            return CompletedFeature(doc, feature, "coordinate_system");
        }

        public object TransformCoordinates(InspectCoordinatesRequest request)
        {
            var doc = RequireActiveDocument();
            ValidateFinite(request.x_mm, "x_mm");
            ValidateFinite(request.y_mm, "y_mm");
            ValidateFinite(request.z_mm, "z_mm");
            var coordinateName = NormalizeCoordinateName(request.coordinate_system);
            IMathTransform transform = null;
            if (coordinateName.Length > 0)
            {
                if (request.to_global != (doc as IPartDoc != null))
                {
                    throw new ApiException(ErrorCodes.UnsupportedDocument, "当前版本只支持在零件读取自定义坐标系；请对其它文档使用模型全局坐标。", "GetCoordinateSystemTransformByName is scoped to part documents.", 400);
                }
                transform = GetCoordinateTransform(doc, coordinateName);
                if (transform == null)
                {
                    throw EngineeringReferenceError("没有找到坐标系，请先重新查看坐标系列表。");
                }
            }

            var inverse = transform == null || request.to_global ? null : transform.Inverse() as IMathTransform;
            if (transform != null && inverse == null)
            {
                throw EngineeringReferenceError("坐标系变换不可逆，请重新读取坐标系。");
            }

            var result = request.to_global
                ? (transform == null
                    ? new[] { request.x_mm, request.y_mm, request.z_mm }
                    : ApplyCoordinatePoint(doc, transform, new[] { request.x_mm * MmToM, request.y_mm * MmToM, request.z_mm * MmToM }))
                : (transform == null
                    ? new[] { request.x_mm, request.y_mm, request.z_mm }
                    : ApplyCoordinatePoint(doc, inverse, new[] { request.x_mm * MmToM, request.y_mm * MmToM, request.z_mm * MmToM }));

            return new Dictionary<string, object>
            {
                { "input_coordinate_system", request.to_global ? (coordinateName.Length == 0 ? "global" : coordinateName) : "global" },
                { "output_coordinate_system", request.to_global ? "global" : (coordinateName.Length == 0 ? "global" : coordinateName) },
                { "position_mm", new[] { Round(result[0]), Round(result[1]), Round(result[2]) } }
            };
        }

        private static IFeature CreatePointAtSketchOrigin(IModelDoc2 doc)
        {
            doc.SketchManager.Insert3DSketch(true);
            var active = doc.SketchManager.ActiveSketch;
            if (active == null)
            {
                throw new InvalidOperationException("Cannot create a 3D sketch regardless of active model language.");
            }

            var point = doc.SketchManager.CreatePoint(0.0, 0.0, 0.0);
            doc.SketchManager.Insert3DSketch(true);
            if (point == null)
            {
                throw new InvalidOperationException("3D origin point was not created.");
            }

            return GetLastSketchFeature(doc);
        }

        private static IDictionary<string, object> CompletedEngineeringFeature(
            IModelDoc2 doc,
            string expectedType,
            string kind)
        {
            var found = EnumerateTopFeatures(doc).FirstOrDefault(
                item => string.Equals(item.GetTypeName2(), expectedType, StringComparison.Ordinal));
            if (found == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "SolidWorks 没有生成参考几何，请检查模型和输入。",
                    "Expected feature type " + expectedType + " was not found.",
                    500);
            }

            return CompletedFeature(doc, found, kind);
        }

        private static IDictionary<string, object> CompletedFeature(
            IModelDoc2 doc,
            IFeature feature,
            string kind)
        {
            doc.ForceRebuild3(false);
            doc.ClearSelection2(true);
            var name = feature.Name;
            return new Dictionary<string, object>
            {
                { "feature_name", name },
                { "feature_type", feature.GetTypeName2() },
                { "geometry_kind", kind },
                { "reference_key", "feature:" + name + ":id=" + feature.GetID() },
                { "binding_scope", "current_document_until_rebuild" },
                { "persistent_across_rename", false }
            };
        }

        private static IMathTransform GetCoordinateTransform(IModelDoc2 doc, string coordinateName)
        {
            try
            {
                return doc.Extension.GetCoordinateSystemTransformByName(coordinateName) as IMathTransform;
            }
            catch
            {
                return null;
            }
        }

        private Dictionary<string, object> FrameFromTransform(
            IModelDoc2 doc,
            IMathTransform transform,
            string name)
        {
            var axes = transform.ArrayData as double[];
            if (axes == null || axes.Length < 12)
            {
                throw new ApiException(ErrorCodes.InternalError, "坐标系变换数据不完整。", "MathTransform.ArrayData has fewer than 13 values.", 500);
            }

            var origin = ApplyCoordinatePoint(doc, transform, new[] { 0.0, 0.0, 0.0 });
            return new Dictionary<string, object>
            {
                { "name", name },
                { "origin_global_mm", new[] { Round(origin[0]), Round(origin[1]), Round(origin[2]) } },
                { "x_axis_global", new[] { Round(axes[0]), Round(axes[1]), Round(axes[2]) } },
                { "y_axis_global", new[] { Round(axes[3]), Round(axes[4]), Round(axes[5]) } },
                { "z_axis_global", new[] { Round(axes[6]), Round(axes[7]), Round(axes[8]) } },
                { "units", "mm" },
                { "coordinate_system", "global" }
            };
        }

        private static Dictionary<string, object> DefaultEngineeringFrame(IModelDoc2 doc)
        {
            return new Dictionary<string, object>
            {
                { "name", "global" },
                { "kind", "global" },
                { "origin_global_mm", new[] { 0.0, 0.0, 0.0 } },
                { "x_axis_global", new[] { 1.0, 0.0, 0.0 } },
                { "y_axis_global", new[] { 0.0, 1.0, 0.0 } },
                { "z_axis_global", new[] { 0.0, 0.0, 1.0 } },
                { "units", "mm" },
                { "coordinate_system", "global" }
            };
        }

        private double[] ApplyCoordinatePoint(IModelDoc2 doc, IMathTransform transform, double[] coordinates)
        {
            var mathUtility = GetActiveMathUtility();
            if (mathUtility == null || transform == null || coordinates == null || coordinates.Length < 3 ||
                coordinates.Any(value => double.IsNaN(value) || double.IsInfinity(value)))
            {
                throw EngineeringReferenceError("坐标系服务暂不可用，请重试。");
            }

            var pointData = new double[] { coordinates[0], coordinates[1], coordinates[2] };
            var mathPoint = mathUtility.CreatePoint(pointData) as IMathPoint;
            if (mathPoint == null)
            {
                throw EngineeringReferenceError("坐标系变换没有得到有效坐标，请重新读取坐标系。");
            }

            var vector = mathPoint.ConvertToVector() as IMathVector;
            var transformed = vector == null ? null : mathPoint.MultiplyTransform(transform) as IMathPoint;
            if (transformed != null)
            {
                var values = transformed.ArrayData as double[];
                if (values != null && values.Length >= 3 && values.Take(3).All(value => !double.IsNaN(value) && !double.IsInfinity(value)))
                {
                    return new[] { values[0] * MToMm, values[1] * MToMm, values[2] * MToMm };
                }
            }

            var output = transform.ArrayData == null || vector == null ? null : vector.MultiplyTransform(transform) as IMathVector;
            var converted = output == null ? null : output.ArrayData as double[];
            if (converted == null || converted.Length < 3 || converted.Take(3).Any(value => double.IsNaN(value) || double.IsInfinity(value)))
            {
                throw EngineeringReferenceError("坐标系变换没有得到有效坐标，请重新读取坐标系。");
            }

            return new[] { converted[0] * MToMm, converted[1] * MToMm, converted[2] * MToMm };
        }

        private IMathUtility GetActiveMathUtility()
        {
            return _swApp.GetMathUtility() as IMathUtility;
        }

        private static IEnumerable<IFeature> EnumerateTopFeatures(IModelDoc2 doc)
        {
            var feature = doc.FirstFeature() as IFeature;
            while (feature != null)
            {
                yield return feature;
                feature = feature.GetNextFeature() as IFeature;
            }
        }

        private static string NormalizeCoordinateName(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        private static string NormalizeEngineeringToken(string value, string name)
        {
            var result = (value ?? string.Empty).Trim().ToLowerInvariant();
            if (result.Length == 0)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, name + " 不能为空。", name + " missing.", 400);
            }

            return result;
        }

    }
}
