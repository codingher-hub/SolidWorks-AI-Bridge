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
        private double[] TransformOriginMm(IMathTransform transform)
        {
            if (transform == null)
            {
                return new[] { 0.0, 0.0, 0.0 };
            }

            var origin = ToAssemblyPointMm(new[] { 0.0, 0.0, 0.0 }, transform) as double[];
            return origin ?? new[] { 0.0, 0.0, 0.0 };
        }

        private object ToAssemblyPointMm(double[] point, IMathTransform transform)
        {
            if (point == null || point.Length < 3 || transform == null)
            {
                return null;
            }

            var mathUtility = _swApp.GetMathUtility() as IMathUtility;
            var mathPoint = mathUtility == null ? null : mathUtility.CreatePoint(point) as IMathPoint;
            var transformed = mathPoint == null ? null : mathPoint.MultiplyTransform(transform) as IMathPoint;
            var data = transformed == null ? null : transformed.ArrayData as double[];
            return data == null || data.Length < 3
                ? null
                : new[] { Round(data[0] * MToMm), Round(data[1] * MToMm), Round(data[2] * MToMm) };
        }

        private object ToAssemblyVector(double[] vector, IMathTransform transform)
        {
            if (vector == null || vector.Length < 3 || transform == null)
            {
                return null;
            }

            var mathUtility = _swApp.GetMathUtility() as IMathUtility;
            var mathVector = mathUtility == null ? null : mathUtility.CreateVector(vector) as IMathVector;
            var transformed = mathVector == null ? null : mathVector.MultiplyTransform(transform) as IMathVector;
            var data = transformed == null ? null : transformed.ArrayData as double[];
            return data == null || data.Length < 3
                ? null
                : new[] { Round(data[0]), Round(data[1]), Round(data[2]) };
        }
    }
}
