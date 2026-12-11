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

        public object CaptureViewport(CaptureViewportRequest request)
        {
            var doc = RequireActiveDocument();
            var viewName = string.IsNullOrWhiteSpace(request.view) ? "isometric" : request.view.ToLowerInvariant();
            var viewId = ResolveViewId(viewName, request.view);
            doc.ShowNamedView2("", viewId);
            doc.ViewZoomtofit2();
            var imageBase64 = CaptureViewportPng(doc);
            return new Dictionary<string, object>
            {
                { "view", viewName },
                { "width", 1280 },
                { "height", 960 },
                { "image_base64", imageBase64 }
            };
        }

        private static int ResolveViewId(string viewName, string original)
        {
            switch (viewName)
            {
                case "front":
                    return (int)swStandardViews_e.swFrontView;
                case "top":
                    return (int)swStandardViews_e.swTopView;
                case "right":
                    return (int)swStandardViews_e.swRightView;
                case "isometric":
                    return (int)swStandardViews_e.swIsometricView;
                default:
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "view 只能是 isometric、front、top 或 right。",
                        "Unsupported view: " + original,
                        400);
            }
        }

        private static string CaptureViewportPng(IModelDoc2 doc)
        {
            var bmpPath = Path.Combine(Path.GetTempPath(), "sw_cap_" + Guid.NewGuid().ToString("N") + ".bmp");
            var pngPath = Path.ChangeExtension(bmpPath, ".png");
            try
            {
                if (!doc.SaveBMP(bmpPath, 1280, 960))
                {
                    throw new ApiException(
                        ErrorCodes.CaptureFailed,
                        "SolidWorks 截图保存失败。",
                        "SaveBMP returned false.",
                        500);
                }

                using (var bitmap = new Bitmap(bmpPath))
                {
                    bitmap.Save(pngPath, ImageFormat.Png);
                }

                return Convert.ToBase64String(File.ReadAllBytes(pngPath));
            }
            finally
            {
                TryDelete(bmpPath);
                TryDelete(pngPath);
            }
        }

        public object Undo(UndoRequest request)
        {
            if (request.steps < 1 || request.steps > 20)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "撤销步数必须在 1 到 20 之间。",
                    "steps=" + request.steps,
                    400);
            }

            var doc = RequireActiveDocument();
            doc.EditUndo2(request.steps);
            InvalidateFaceCache();
            doc.ClearSelection2(true);
            return new Dictionary<string, object> { { "undone_steps", request.steps } };
        }

    }
}
