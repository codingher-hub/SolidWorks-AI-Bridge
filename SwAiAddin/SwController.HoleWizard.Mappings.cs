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
        private static string NormalizeMetricSize(string size)
        {
            var normalized = (size ?? string.Empty).Trim().ToUpperInvariant();
            var separator = normalized.IndexOf('X');
            if (separator > 0)
            {
                normalized = normalized.Substring(0, separator).Trim();
            }

            return normalized;
        }

        private static int MapHoleStandard(string standard)
        {
            switch ((standard ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "iso":
                    return (int)swWzdHoleStandards_e.swStandardISO;
                case "ansi_metric":
                    return (int)swWzdHoleStandards_e.swStandardAnsiMetric;
                case "gb":
                    return (int)swWzdHoleStandards_e.swStandardGB;
                case "din":
                    return (int)swWzdHoleStandards_e.swStandardDIN;
                case "jis":
                    return (int)swWzdHoleStandards_e.swStandardJIS;
                default:
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "standard 只支持 iso、ansi_metric、gb、din、jis。",
                        "standard=" + standard,
                        400);
            }
        }

        private static int MapHoleFastener(string standard, string fastener)
        {
            var standardKey = (standard ?? string.Empty).Trim().ToLowerInvariant();
            var fastenerKey = string.IsNullOrWhiteSpace(fastener)
                ? "socket_head_cap_screw"
                : fastener.Trim().ToLowerInvariant();
            switch (fastenerKey)
            {
                case "socket_head_cap_screw":
                    return MapSocketHeadFastener(standardKey);
                case "hex_cap_screw":
                    return MapHexCapFastener(standardKey);
                case "flat_head_82":
                    return MapFlatHeadFastener(standardKey);
                case "pan_head":
                    return MapPanHeadFastener(standardKey);
                default:
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "当前标准不支持这个 fastener，请使用 socket_head_cap_screw、hex_cap_screw、flat_head_82 或 pan_head。",
                        "standard=" + standard + " fastener=" + fastener,
                        400);
            }
        }

        private static int MapSocketHeadFastener(string standardKey)
        {
            switch (standardKey)
            {
                case "iso": return (int)swWzdHoleStandardFastenerTypes_e.swStandardISOSocketHeadCap;
                case "ansi_metric": return (int)swWzdHoleStandardFastenerTypes_e.swStandardAnsiMetricSocketHeadCapScrew;
                case "gb": return (int)swWzdHoleStandardFastenerTypes_e.swStandardGBHexagonSocketHeadCapScrews;
                case "din": return (int)swWzdHoleStandardFastenerTypes_e.swStandardDINSocketHeadCap;
                case "jis": return (int)swWzdHoleStandardFastenerTypes_e.swStandardJISSocketHeadCap;
                default: return ThrowUnsupportedFastener(standardKey, "socket_head_cap_screw");
            }
        }

        private static int MapHexCapFastener(string standardKey)
        {
            switch (standardKey)
            {
                case "iso": return (int)swWzdHoleStandardFastenerTypes_e.swStandardISOHexCapScrew;
                case "ansi_metric": return (int)swWzdHoleStandardFastenerTypes_e.swStandardAnsiMetricHexCapScrew;
                case "gb": return (int)swWzdHoleStandardFastenerTypes_e.swStandardGBHexagonHeadBoltsGB;
                case "din": return (int)swWzdHoleStandardFastenerTypes_e.swStandardDINHexCapScrew;
                case "jis": return (int)swWzdHoleStandardFastenerTypes_e.swStandardJISHexCapScrew;
                default: return ThrowUnsupportedFastener(standardKey, "hex_cap_screw");
            }
        }

        private static int MapFlatHeadFastener(string standardKey)
        {
            switch (standardKey)
            {
                case "iso": return (int)swWzdHoleStandardFastenerTypes_e.swStandardISOSocketCTSKFlatHead;
                case "ansi_metric": return (int)swWzdHoleStandardFastenerTypes_e.swStandardAnsiMetricFlatHead82;
                case "gb": return (int)swWzdHoleStandardFastenerTypes_e.swStandardGBHexagonLobularSocketCountersunkHeadScrews;
                case "din": return (int)swWzdHoleStandardFastenerTypes_e.swStandardDINSocketCTSKFlatHead;
                case "jis": return (int)swWzdHoleStandardFastenerTypes_e.swStandardJISFlatCTSKHead;
                default: return ThrowUnsupportedFastener(standardKey, "flat_head_82");
            }
        }

        private static int MapPanHeadFastener(string standardKey)
        {
            switch (standardKey)
            {
                case "iso": return (int)swWzdHoleStandardFastenerTypes_e.swStandardISOPan;
                case "ansi_metric": return (int)swWzdHoleStandardFastenerTypes_e.swStandardAnsiMetricPan;
                case "din": return (int)swWzdHoleStandardFastenerTypes_e.swStandardDINPan;
                case "jis": return (int)swWzdHoleStandardFastenerTypes_e.swStandardJISPan;
                default: return ThrowUnsupportedFastener(standardKey, "pan_head");
            }
        }

        private static int ThrowUnsupportedFastener(string standard, string fastener)
        {
            throw new ApiException(
                ErrorCodes.InvalidArgument,
                "当前标准不支持这个 fastener，请使用 socket_head_cap_screw、hex_cap_screw、flat_head_82 或 pan_head。",
                "standard=" + standard + " fastener=" + fastener,
                400);
        }

        private static int MapGeneralHoleType(string holeType)
        {
            switch ((holeType ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "":
                case "counterbore":
                    return (int)swWzdGeneralHoleTypes_e.swWzdCounterBore;
                case "countersink":
                    return (int)swWzdGeneralHoleTypes_e.swWzdCounterSink;
                case "simple":
                    return (int)swWzdGeneralHoleTypes_e.swWzdHole;
                default:
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "hole_type 只支持 counterbore、countersink、simple。",
                        "hole_type=" + holeType,
                        400);
            }
        }

        private static double MetricClearanceDiameterMm(string size)
        {
            switch (size)
            {
                case "M3": return 3.4;
                case "M4": return 4.5;
                case "M5": return 5.5;
                case "M6": return 6.6;
                case "M8": return 9.0;
                case "M10": return 11.0;
                case "M12": return 13.5;
                case "M14": return 15.5;
                case "M16": return 17.5;
                case "M20": return 22.0;
                case "M24": return 26.0;
                default: return 0.0;
            }
        }

        private static void MetricCounterboreDefaults(
            string size,
            out double diameterMm,
            out double depthMm)
        {
            switch (size)
            {
                case "M3": diameterMm = 6.0; depthMm = 3.0; return;
                case "M4": diameterMm = 8.0; depthMm = 4.0; return;
                case "M5": diameterMm = 10.0; depthMm = 5.0; return;
                case "M6": diameterMm = 11.0; depthMm = 6.0; return;
                case "M8": diameterMm = 15.0; depthMm = 8.0; return;
                case "M10": diameterMm = 18.0; depthMm = 10.0; return;
                case "M12": diameterMm = 20.0; depthMm = 12.0; return;
                case "M14": diameterMm = 22.0; depthMm = 14.0; return;
                case "M16": diameterMm = 26.0; depthMm = 16.0; return;
                case "M20": diameterMm = 32.0; depthMm = 20.0; return;
                case "M24": diameterMm = 36.0; depthMm = 24.0; return;
                default: diameterMm = 0.0; depthMm = 0.0; return;
            }
        }
    }
}
