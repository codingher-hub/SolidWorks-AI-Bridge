using System;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        public object SetComponentPose(SetComponentPoseRequest request)
        {
            var name = ValidationNonEmpty(request.component_name, "component_name");
            ValidationFinite(request.rotation_x_deg, "rotation_x_deg");
            ValidationFinite(request.rotation_y_deg, "rotation_y_deg");
            ValidationFinite(request.rotation_z_deg, "rotation_z_deg");
            var doc = RequireAssemblyDocument();
            var assembly = doc as IAssemblyDoc;
            var component = ValidationFindComponent(assembly, name);
            if (ValidationHasChildrenOrExternals(component))
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "暂不支持直接设置子装配或外部参考组件，避免破坏父组件位置。", name, 400);
            }
            if (component.IsFixed())
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "该组件被固定，请先解除固定后再设置位置。", name, 400);
            }
            var mates = component.GetMates() as object[];
            if (mates != null && mates.Length > 0)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "该组件已经添加配合，当前接口只移动无配合的组件；请先编辑或压缩配合。", name, 400);
            }
            var oldTransform = component.Transform2 as IMathTransform;
            var oldData = ValidationTransformData(oldTransform);
            if (oldData == null)
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "无法读取组件位姿。", name, 400);
            }
            var oldPosition = new[] { oldData[3], oldData[7], oldData[11] };
            var targetPosition = new[]
            {
                request.x_mm.HasValue ? ValidationFinite(request.x_mm.Value, "x_mm") * MmToM : oldPosition[0],
                request.y_mm.HasValue ? ValidationFinite(request.y_mm.Value, "y_mm") * MmToM : oldPosition[1],
                request.z_mm.HasValue ? ValidationFinite(request.z_mm.Value, "z_mm") * MmToM : oldPosition[2]
            };
            var rotation = new[] { request.rotation_x_deg, request.rotation_y_deg, request.rotation_z_deg };
            var utility = _swApp.GetMathUtility() as IMathUtility;
            if (utility == null)
            {
                throw new ApiException(ErrorCodes.InternalError, "SolidWorks 数学工具不可用。", "GetMathUtility failed.", 500);
            }
            var matrix = ValidationPoseMatrix(utility, targetPosition, rotation);
            if (!component.SetTransformAndSolve2((MathTransform)matrix))
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "组件位姿写入失败，请检查配合和父组件。", name, 500);
            }
            var result = true;
            if (request.rebuild)
            {
                result = doc.EditRebuild3();
                if (!result)
                {
                    throw new ApiException(ErrorCodes.FeatureCreateFailed, "组件位姿已提交但模型重建失败，请撤销并检查模型。", name, 500);
                }
            }
            InvalidateAssemblyFaceCache();
            InvalidateFaceCache();
            InvalidateEdgeCache();
            var actual = component.Transform2 as IMathTransform;
            var actualData = ValidationTransformData(actual);
            if (actualData == null)
            {
                throw new ApiException(ErrorCodes.InternalError, "组件位姿无法回读。", name, 500);
            }
            return new Dictionary<string, object>
            {
                { "component_name", name },
                { "coordinate_system", "assembly_global" },
                { "position_mm", new[] { Round(actualData[3] * MToMm), Round(actualData[7] * MToMm), Round(actualData[11] * MToMm) } },
                { "rotation_xyz_deg", ValidationRotationDegrees(actual) },
                { "rotation_order", "Rz * Ry * Rx" },
                { "rebuilt", result },
                { "topology_cache_invalidated", true }
            };
        }
    }
}
