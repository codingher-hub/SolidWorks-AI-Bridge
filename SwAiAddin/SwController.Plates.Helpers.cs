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
        private static void CreatePlateProfile(
            ISketchManager sketchManager,
            double lengthMm,
            double widthMm,
            double cornerRadiusMm)
        {
            var halfLength = lengthMm * MmToM / 2.0;
            var halfWidth = widthMm * MmToM / 2.0;
            var radius = cornerRadiusMm * MmToM;

            if (radius <= 0.0)
            {
                var rectangle = sketchManager.CreateCornerRectangle(
                    -halfLength,
                    -halfWidth,
                    0.0,
                    halfLength,
                    halfWidth,
                    0.0);
                if (rectangle == null)
                {
                    throw new ApiException(
                        ErrorCodes.FeatureCreateFailed,
                        "底板矩形草图创建失败。",
                        "CreateCornerRectangle returned null.",
                        500);
                }

                return;
            }

            var xMin = -halfLength;
            var xMax = halfLength;
            var yMin = -halfWidth;
            var yMax = halfWidth;

            var bottom = CreateSketchLine(sketchManager, xMin, yMin, xMax, yMin);
            var right = CreateSketchLine(sketchManager, xMax, yMin, xMax, yMax);
            var top = CreateSketchLine(sketchManager, xMax, yMax, xMin, yMax);
            var left = CreateSketchLine(sketchManager, xMin, yMax, xMin, yMin);

            CreatePlateFillet(sketchManager, bottom, right, radius);
            CreatePlateFillet(sketchManager, right, top, radius);
            CreatePlateFillet(sketchManager, top, left, radius);
            CreatePlateFillet(sketchManager, left, bottom, radius);
        }

        private static ISketchSegment CreateSketchLine(
            ISketchManager sketchManager,
            double x1,
            double y1,
            double x2,
            double y2)
        {
            var segment = sketchManager.CreateLine(x1, y1, 0.0, x2, y2, 0.0) as ISketchSegment;
            if (segment == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "底板矩形轮廓创建失败。",
                    "CreateLine returned null.",
                    500);
            }

            return segment;
        }

        private static void CreatePlateFillet(
            ISketchManager sketchManager,
            ISketchSegment first,
            ISketchSegment second,
            double radius)
        {
            first.Select4(false, null);
            second.Select4(true, null);

            var fillet = sketchManager.CreateFillet(
                radius,
                (int)swConstrainedCornerAction_e.swConstrainedCornerDeleteGeometry);
            if (fillet == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "底板圆角创建失败，请检查圆角半径。",
                    "ISketchManager.CreateFillet returned null.",
                    500);
            }
        }

        private static void ValidateCornerRadius(double lengthMm, double widthMm, double cornerRadiusMm)
        {
            ValidateFinite(cornerRadiusMm, "corner_radius_mm");
            if (cornerRadiusMm < 0.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "corner_radius_mm 不能小于 0。",
                    "corner_radius_mm=" + cornerRadiusMm,
                    400);
            }

            var limit = Math.Min(lengthMm, widthMm) / 2.0;
            if (cornerRadiusMm >= limit)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "corner_radius_mm 必须小于底板短边的一半。",
                    "corner_radius_mm=" + cornerRadiusMm,
                    400);
            }
        }

        private static double[] MergeBox(double[] current, double[] next)
        {
            if (current == null)
            {
                return new[] { next[0], next[1], next[2], next[3], next[4], next[5] };
            }

            return new[]
            {
                Math.Min(current[0], next[0]),
                Math.Min(current[1], next[1]),
                Math.Min(current[2], next[2]),
                Math.Max(current[3], next[3]),
                Math.Max(current[4], next[4]),
                Math.Max(current[5], next[5])
            };
        }
    }
}
