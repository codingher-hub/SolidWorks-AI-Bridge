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
        private sealed class StandardHoleSettings
        {
            public int StandardIndex { get; set; }
            public int FastenerIndex { get; set; }
            public int GenericHoleType { get; set; }
            public string NormalizedSize { get; set; }
            public double HoleDiameterMm { get; set; }
            public bool IsCounterbore { get; set; }
            public double CounterboreDiameterMm { get; set; }
            public double CounterboreDepthMm { get; set; }
            public double HeadClearanceMm { get; set; }
            public double Depth { get; set; }
            public short EndType { get; set; }
        }

        private static StandardHoleSettings ResolveStandardHoleSettings(StandardHolesRequest request)
        {
            var normalizedSize = NormalizeMetricSize(request.size);
            if (string.IsNullOrWhiteSpace(normalizedSize))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "size 不能为空，例如 M6。",
                    "size is empty.",
                    400);
            }

            var holeDiameterMm = ResolveHoleDiameter(normalizedSize, request.hole_diameter_mm);
            var genericHoleType = MapGeneralHoleType(request.hole_type);
            var isCounterbore = genericHoleType == (int)swWzdGeneralHoleTypes_e.swWzdCounterBore;
            ResolveCounterboreSettings(
                normalizedSize,
                isCounterbore,
                holeDiameterMm,
                request,
                out var counterboreDiameterMm,
                out var counterboreDepthMm,
                out var headClearanceMm);

            return new StandardHoleSettings
            {
                StandardIndex = MapHoleStandard(request.standard),
                FastenerIndex = MapHoleFastener(request.standard, request.fastener),
                GenericHoleType = genericHoleType,
                NormalizedSize = normalizedSize,
                HoleDiameterMm = holeDiameterMm,
                IsCounterbore = isCounterbore,
                CounterboreDiameterMm = counterboreDiameterMm,
                CounterboreDepthMm = counterboreDepthMm,
                HeadClearanceMm = headClearanceMm,
                Depth = request.through_all ? -1.0 : request.depth_mm * MmToM,
                EndType = request.through_all
                    ? (short)swEndConditions_e.swEndCondThroughAll
                    : (short)swEndConditions_e.swEndCondBlind
            };
        }

        private static double ResolveHoleDiameter(string normalizedSize, double requestedDiameterMm)
        {
            var holeDiameterMm = requestedDiameterMm > 0.0
                ? requestedDiameterMm
                : MetricClearanceDiameterMm(normalizedSize);
            if (holeDiameterMm <= 0.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "当前尺寸没有内置默认孔径，请显式提供 hole_diameter_mm。",
                    "size=" + normalizedSize,
                    400);
            }

            return holeDiameterMm;
        }

        private static void ResolveCounterboreSettings(
            string normalizedSize,
            bool isCounterbore,
            double holeDiameterMm,
            StandardHolesRequest request,
            out double counterboreDiameterMm,
            out double counterboreDepthMm,
            out double headClearanceMm)
        {
            counterboreDiameterMm = 0.0;
            counterboreDepthMm = 0.0;
            headClearanceMm = 0.0;
            if (!isCounterbore)
            {
                return;
            }

            MetricCounterboreDefaults(
                normalizedSize,
                out var defaultCounterboreDiameter,
                out var defaultCounterboreDepth);
            counterboreDiameterMm = request.counterbore_diameter_mm > 0.0
                ? request.counterbore_diameter_mm
                : defaultCounterboreDiameter;
            counterboreDepthMm = request.counterbore_depth_mm > 0.0
                ? request.counterbore_depth_mm
                : defaultCounterboreDepth;
            headClearanceMm = request.head_clearance_mm;

            if (counterboreDiameterMm <= 0.0 || counterboreDepthMm <= 0.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "当前尺寸没有内置沉台默认值，请显式提供 counterbore_diameter_mm 和 counterbore_depth_mm。",
                    "size=" + normalizedSize,
                    400);
            }

            if (counterboreDiameterMm <= holeDiameterMm)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "counterbore_diameter_mm 必须大于实际通孔直径。",
                    "hole_diameter_mm=" + holeDiameterMm +
                    " counterbore_diameter_mm=" + counterboreDiameterMm,
                    400);
            }
        }
    }
}
