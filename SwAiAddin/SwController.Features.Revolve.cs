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
        private IFeature SelectRevolveInputs(IModelDoc2 doc, RevolveSketchRequest request)
        {
            var axisEdge = GetCachedEdge(doc, request.axis_edge_id);
            ValidateLinearDirection(axisEdge, "axis_edge_id");
            var axisEntity = axisEdge as IEntity;
            if (axisEntity == null)
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "旋转轴边无法转换为可选实体。",
                    "Edge does not implement IEntity.",
                    400);
            }

            var sketchFeature = GetFeature(doc, request.sketch_name);
            doc.ClearSelection2(true);
            var selectionManager = doc.SelectionManager as ISelectionMgr;
            var selectData = selectionManager == null
                ? null
                : selectionManager.CreateSelectData();
            if (selectData == null)
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "无法准备旋转轴选择数据。",
                    "CreateSelectData returned null.",
                    400);
            }

            selectData.Mark = 16;
            if (!axisEntity.Select4(false, selectData))
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "选择旋转轴失败，请重新扫描模型。",
                    "Axis edge Select4 returned false.",
                    400);
            }

            if (!sketchFeature.Select2(true, 0))
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "选择旋转草图失败。",
                    "Sketch Select2 returned false.",
                    400);
            }

            return sketchFeature;
        }

        private static IFeature CreateRevolveFeature(
            IModelDoc2 doc,
            RevolveSketchRequest request,
            IFeature sketchFeature)
        {
            return doc.FeatureManager.FeatureRevolve2(
                true,
                true,
                false,
                request.is_cut,
                request.reverse,
                false,
                (int)swEndConditions_e.swEndCondBlind,
                0,
                request.angle_deg * DegToRad,
                0.0,
                false,
                false,
                0.0,
                0.0,
                0,
                0.0,
                0.0,
                request.merge,
                true,
                true) as IFeature;
        }
    }
}
