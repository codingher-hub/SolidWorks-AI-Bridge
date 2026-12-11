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
        private static IFeature CreateExtrudeCut(
            IModelDoc2 doc,
            ExtrudeSketchRequest request,
            IFeature sketchFeature)
        {
            var endCondition = request.through_all
                ? (int)swEndConditions_e.swEndCondThroughAll
                : (int)swEndConditions_e.swEndCondBlind;
            var depthM = request.through_all ? 0.0 : request.depth_mm * MmToM;
            var hasDraft = request.draft_angle_deg > 0.0;
            var draftRad = request.draft_angle_deg * DegToRad;
            return doc.FeatureManager.FeatureCut4(
                true,
                false,
                request.reverse,
                endCondition,
                0,
                depthM,
                0.0,
                hasDraft,
                false,
                false,
                false,
                draftRad,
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

        private static IFeature CreateExtrudeBoss(
            IModelDoc2 doc,
            ExtrudeSketchRequest request,
            IFeature sketchFeature)
        {
            var endCondition = request.through_all
                ? (int)swEndConditions_e.swEndCondThroughAll
                : (int)swEndConditions_e.swEndCondBlind;
            var depthM = request.through_all ? 0.0 : request.depth_mm * MmToM;
            var hasDraft = request.draft_angle_deg > 0.0;
            var draftRad = request.draft_angle_deg * DegToRad;
            return doc.FeatureManager.FeatureExtrusion3(
                true,
                false,
                request.reverse,
                endCondition,
                0,
                depthM,
                0.0,
                hasDraft,
                false,
                false,
                false,
                draftRad,
                0.0,
                false,
                false,
                false,
                false,
                request.merge,
                true,
                true,
                (int)swStartConditions_e.swStartSketchPlane,
                0.0,
                false) as IFeature;
        }
    }
}
