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
        private static int MapMateType(string mateType)
        {
            switch ((mateType ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "":
                case "coincident":
                    return (int)swMateType_e.swMateCOINCIDENT;
                case "concentric":
                    return (int)swMateType_e.swMateCONCENTRIC;
                case "perpendicular":
                    return (int)swMateType_e.swMatePERPENDICULAR;
                case "parallel":
                    return (int)swMateType_e.swMatePARALLEL;
                case "distance":
                    return (int)swMateType_e.swMateDISTANCE;
                case "angle":
                    return (int)swMateType_e.swMateANGLE;
                default:
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "mate_type 只支持 coincident、concentric、perpendicular、parallel、distance、angle。",
                        "mate_type=" + mateType,
                        400);
            }
        }

        private static int MapMateAlign(string align)
        {
            switch ((align ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "":
                case "closest":
                    return (int)swMateAlign_e.swMateAlignCLOSEST;
                case "aligned":
                    return (int)swMateAlign_e.swMateAlignALIGNED;
                case "anti_aligned":
                    return (int)swMateAlign_e.swMateAlignANTI_ALIGNED;
                default:
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "align 只支持 closest、aligned、anti_aligned。",
                        "align=" + align,
                        400);
            }
        }
    }
}
