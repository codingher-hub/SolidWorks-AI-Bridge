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
        public object ShellFaces(ShellFacesRequest request)
        {
            ValidatePositive(request.thickness_mm, "thickness_mm");
            if (request.face_ids == null || request.face_ids.Count > 50)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "face_ids 必须是 0 到 50 个面编号的列表。",
                    "face_ids=" + (request.face_ids == null ? "null" : request.face_ids.Count.ToString()),
                    400);
            }

            var doc = RequirePartDocument();
            SelectFaces(doc, request.face_ids);
            doc.InsertFeatureShell(request.thickness_mm * MmToM, request.outward);
            var feature = GetLastFeature(doc);
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "抽壳创建失败。",
                    "No feature found after InsertFeatureShell.",
                    500);
            }

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "face_ids", request.face_ids },
                { "thickness_mm", request.thickness_mm },
                { "outward", request.outward }
            };
        }

    }
}
