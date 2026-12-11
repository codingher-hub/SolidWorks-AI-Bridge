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

        public object NewPart()
        {
            var doc = CreateNewDocument("part", null, out var template);
            return new Dictionary<string, object>
            {
                { "title", doc.GetTitle() },
                { "template", template }
            };
        }

        public object CreateBox(CreateBoxRequest request)
        {
            ValidatePositive(request.length_mm, "length_mm");
            ValidatePositive(request.width_mm, "width_mm");
            ValidatePositive(request.height_mm, "height_mm");
            var doc = RequirePartDocument();
            CreateBoxSketch(doc, request);
            var feature = ExtrudeBox(doc, request.height_mm);
            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "length_mm", request.length_mm },
                { "width_mm", request.width_mm },
                { "height_mm", request.height_mm }
            };
        }

        private static void CreateBoxSketch(IModelDoc2 doc, CreateBoxRequest request)
        {
            var sketchManager = doc.SketchManager;
            if (sketchManager == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "无法获取草图管理器。",
                    "SketchManager is null.",
                    500);
            }

            doc.ClearSelection2(true);
            SelectDefaultPlane(doc, 1);
            sketchManager.InsertSketch(true);
            var halfLength = request.length_mm * MmToM / 2.0;
            var halfWidth = request.width_mm * MmToM / 2.0;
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
                    "长方体草图创建失败。",
                    "CreateCornerRectangle returned null.",
                    500);
            }

            sketchManager.InsertSketch(true);
        }

        private static IFeature ExtrudeBox(IModelDoc2 doc, double heightMm)
        {
            var feature = doc.FeatureManager.FeatureExtrusion3(
                true,
                false,
                false,
                (int)swEndConditions_e.swEndCondBlind,
                0,
                heightMm * MmToM,
                0.0,
                false,
                false,
                false,
                false,
                0.0,
                0.0,
                false,
                false,
                false,
                false,
                true,
                true,
                true,
                (int)swStartConditions_e.swStartSketchPlane,
                0.0,
                false) as IFeature;
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "长方体拉伸失败，请检查尺寸和草图状态。",
                    "FeatureExtrusion3 returned null.",
                    500);
            }

            return feature;
        }

    }
}
