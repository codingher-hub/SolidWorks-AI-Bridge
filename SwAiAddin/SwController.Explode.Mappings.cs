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
        private static List<string> GetExplodedViewNames(IAssemblyDoc assembly)
        {
            var result = new List<string>();
            var names = assembly.GetExplodedViewNames() as object[];
            if (names == null)
            {
                return result;
            }

            foreach (var name in names)
            {
                var text = name as string;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    result.Add(text);
                }
            }

            return result;
        }

        private static int MapExplodeDirection(string direction)
        {
            switch ((direction ?? "z").Trim().ToLowerInvariant())
            {
                case "x":
                    return (int)swExplodeDirectionIndex_e.swExplodeDirectionIndex_XAxis;
                case "y":
                    return (int)swExplodeDirectionIndex_e.swExplodeDirectionIndex_YAxis;
                case "z":
                case "":
                    return (int)swExplodeDirectionIndex_e.swExplodeDirectionIndex_ZAxis;
                default:
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "direction 只支持 x、y、z。",
                        "direction=" + direction,
                        400);
            }
        }
    }
}
