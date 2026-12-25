using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        private static double ValidationFinite(double value, string field)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ApiException(ErrorCodes.InvalidArgument, field + " 必须是有限数。", field, 400);
            }
            return value;
        }

        private static string ValidationNonEmpty(string value, string field)
        {
            var normalized = (value ?? string.Empty).Trim();
            if (normalized.Length == 0)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, field + " 不能为空。", field, 400);
            }
            return normalized;
        }

        private static double ValidationLengthMm(double systemValueM)
        {
            return Round(ValidationFinite(systemValueM, "system value") * MToMm);
        }

        private static double ValidationAngleDeg(double systemValueRad)
        {
            return Round(ValidationFinite(systemValueRad, "system value") / DegToRad);
        }

        private static double ValidationInputLength(double valueMm)
        {
            return ValidationFinite(valueMm, "length_mm") * MmToM;
        }

        private static double ValidationInputAngle(double valueDeg)
        {
            return ValidationFinite(valueDeg, "angle_deg") * DegToRad;
        }

        private static IComponent2 ValidationFindComponent(IAssemblyDoc assembly, string name)
        {
            var component = assembly.GetComponentByName(name);
            if (component == null)
            {
                throw new ApiException(ErrorCodes.InvalidArgument, "找不到该零部件，请重新扫描装配体后再试。", name, 400);
            }
            if (component.IsSuppressed())
            {
                throw new ApiException(ErrorCodes.UnsupportedDocument, "该零部件被压缩，请先还原再操作。", name, 400);
            }
            return component;
        }

        private static bool ValidationHasChildrenOrExternals(IComponent2 component)
        {
            var children = component.GetChildren() as object[];
            return children != null && children.Length > 0;
        }

        private static double[] ValidationTransformData(IMathTransform transform)
        {
            var data = transform == null ? null : transform.ArrayData as double[];
            return data != null && data.Length == 16 ? data : null;
        }

        private static double[] ValidationRotationDegrees(IMathTransform transform)
        {
            var data = ValidationTransformData(transform);
            if (data == null)
            {
                throw new ApiException(ErrorCodes.InternalError, "读取组件朝向失败。", "Transform2.ArrayData is unavailable.", 500);
            }
            var pitch = Math.Asin(Math.Max(-1.0, Math.Min(1.0, -data[1])));
            double roll;
            double yaw;
            if (Math.Abs(data[1]) < 0.999999)
            {
                roll = Math.Atan2(data[5], data[9]);
                yaw = Math.Atan2(data[4], data[0]);
            }
            else
            {
                roll = 0.0;
                yaw = Math.Atan2(-data[8], data[10]);
            }
            return new[] { Round(roll / DegToRad), Round(pitch / DegToRad), Round(yaw / DegToRad) };
        }

        private static IMathTransform ValidationPoseMatrix(IMathUtility utility, double[] originM, double[] rotationDeg)
        {
            var data = new double[16];
            data[15] = 1.0;
            data[0] = 1.0;
            data[5] = 1.0;
            data[10] = 1.0;
            data[3] = originM[0];
            data[7] = originM[1];
            data[11] = originM[2];
            var transform = utility.CreateTransform(data) as IMathTransform;
            if (transform == null)
            {
                throw new ApiException(ErrorCodes.FeatureCreateFailed, "无法创建组件位姿。", "CreateTransform failed.", 500);
            }
            var axes = new[]
            {
                new[] { 1.0, 0.0, 0.0 },
                new[] { 0.0, 1.0, 0.0 },
                new[] { 0.0, 0.0, 1.0 }
            };
            for (var index = 0; index < 3; index++)
            {
                var angle = rotationDeg[index] * DegToRad;
                var vector = utility.CreateVector(axes[index]) as IMathVector;
                var point = utility.CreatePoint(originM) as IMathPoint;
                if (vector == null || point == null)
                {
                    throw new ApiException(ErrorCodes.InternalError, "无法创建旋转轴。", "MathUtility returned null.", 500);
                }
                var axisTransform = utility.CreateTransformRotateAxis(point, vector, angle) as IMathTransform;
                if (axisTransform == null)
                {
                    throw new ApiException(ErrorCodes.InternalError, "无法创建旋转矩阵。", "CreateTransformRotateAxis returned null.", 500);
                }
                transform = transform.IMultiply((MathTransform)axisTransform);
                if (transform == null)
                {
                    throw new ApiException(ErrorCodes.InternalError, "无法组合组件旋转。", "Multiply returned null.", 500);
                }
            }
            return transform;
        }

    }
}
