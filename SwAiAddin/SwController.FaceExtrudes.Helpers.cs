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
        private ISketch BeginFaceSketch(IModelDoc2 doc, IFace2 face)
        {
            doc.ClearSelection2(true);
            var entity = face as IEntity;
            if (entity == null || !entity.Select4(false, null))
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "选中目标面失败，请重新扫描模型。",
                    "IEntity.Select4 returned false.",
                    400);
            }

            var sketchManager = doc.SketchManager;
            sketchManager.InsertSketch(true);
            var sketch = sketchManager.ActiveSketch;
            if (sketch == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "无法在目标面上创建草图。",
                    "SketchManager.ActiveSketch is null.",
                    500);
            }

            return sketch;
        }

        private void CreateCircleOnFaceSketch(
            IModelDoc2 doc,
            IFace2 face,
            ExtrudeCircleRequest request)
        {
            var sketch = BeginFaceSketch(doc, face);
            var local = ToSketchCoordinates(
                sketch,
                request.center_x_mm,
                request.center_y_mm,
                request.center_z_mm);
            var circle = doc.SketchManager.CreateCircleByRadius(
                local[0],
                local[1],
                0.0,
                request.radius_mm * MmToM);
            if (circle == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "圆形草图创建失败。",
                    "CreateCircleByRadius returned null.",
                    500);
            }

            doc.SketchManager.InsertSketch(true);
        }

        private void CreateRectangleOnFaceSketch(
            IModelDoc2 doc,
            IFace2 face,
            ExtrudeRectangleRequest request)
        {
            var sketch = BeginFaceSketch(doc, face);
            var local = ToSketchCoordinates(
                sketch,
                request.center_x_mm,
                request.center_y_mm,
                request.center_z_mm);
            var halfLength = request.length_mm * MmToM / 2.0;
            var halfWidth = request.width_mm * MmToM / 2.0;
            var rectangle = doc.SketchManager.CreateCornerRectangle(
                local[0] - halfLength,
                local[1] - halfWidth,
                0.0,
                local[0] + halfLength,
                local[1] + halfWidth,
                0.0);
            if (rectangle == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "矩形草图创建失败。",
                    "CreateCornerRectangle returned null.",
                    500);
            }

            doc.SketchManager.InsertSketch(true);
        }

        private static IFeature CreateFaceExtrusionFeature(
            IModelDoc2 doc,
            bool isCut,
            bool reverse,
            double depthMm,
            string failureMessage)
        {
            var feature = isCut
                ? CreateFaceCut(doc, reverse, depthMm)
                : CreateFaceBoss(doc, reverse, depthMm);
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    failureMessage,
                    "Feature creation returned null.",
                    500);
            }

            return feature;
        }

        private static IFeature CreateFaceCut(IModelDoc2 doc, bool reverse, double depthMm)
        {
            return doc.FeatureManager.FeatureCut4(
                true,
                false,
                reverse,
                (int)swEndConditions_e.swEndCondBlind,
                0,
                depthMm * MmToM,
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
                false,
                true,
                true,
                false,
                false,
                false,
                (int)swStartConditions_e.swStartSketchPlane,
                0.0,
                false,
                false) as IFeature;
        }

        private static IFeature CreateFaceBoss(IModelDoc2 doc, bool reverse, double depthMm)
        {
            return doc.FeatureManager.FeatureExtrusion3(
                true,
                false,
                reverse,
                (int)swEndConditions_e.swEndCondBlind,
                0,
                depthMm * MmToM,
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
        }
    }
}
