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
        private double[] ToSketchCoordinates(ISketch sketch, double xMm, double yMm, double zMm)
        {
            var mathUtility = _swApp.GetMathUtility() as IMathUtility;
            if (mathUtility == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "无法获取 SolidWorks 数学工具。",
                    "GetMathUtility returned null.",
                    500);
            }

            var point = mathUtility.CreatePoint(new[]
            {
                xMm * MmToM,
                yMm * MmToM,
                zMm * MmToM
            }) as IMathPoint;
            var sketchPoint = point == null ? null : point.MultiplyTransform(sketch.ModelToSketchTransform) as IMathPoint;
            var local = sketchPoint == null ? null : sketchPoint.ArrayData as double[];
            if (local == null || local.Length < 2)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "全局坐标转换到草图坐标失败。",
                    "ModelToSketchTransform did not return a valid point.",
                    500);
            }

            return local;
        }

        private static ISketch GetActiveSketch(IModelDoc2 doc)
        {
            var sketch = doc.SketchManager.ActiveSketch;
            if (sketch == null)
            {
                throw new ApiException(
                    ErrorCodes.NoActiveSketch,
                    "当前没有活动草图，请先新建或打开草图。",
                    "SketchManager.ActiveSketch is null.",
                    400);
            }

            return sketch;
        }
    }
}
