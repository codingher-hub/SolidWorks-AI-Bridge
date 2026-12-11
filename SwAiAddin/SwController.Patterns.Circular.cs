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
        private static void ValidateCircularPatternRequest(CircularPatternRequest request)
        {
            ValidatePatternFeatureNames(request.feature_names);
            ValidatePatternCount(request.count, "count");
            ValidatePositive(request.spacing_deg, "spacing_deg");
            if (request.spacing_deg >= 360.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "spacing_deg 必须小于 360 度。",
                    "spacing_deg=" + request.spacing_deg,
                    400);
            }

            var hasEdgeAxis = request.axis_edge_id > 0;
            var hasFaceAxis = request.axis_face_id > 0;
            if (hasEdgeAxis == hasFaceAxis)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "axis_edge_id 和 axis_face_id 必须且只能提供一个。",
                    "axis_edge_id=" + request.axis_edge_id +
                    " axis_face_id=" + request.axis_face_id,
                    400);
            }
        }

        private void SelectCircularPatternInputs(
            IModelDoc2 doc,
            CircularPatternRequest request,
            bool hasEdgeAxis,
            out object axisId)
        {
            IEntity axisEntity;
            if (hasEdgeAxis)
            {
                var edge = GetCachedEdge(doc, request.axis_edge_id);
                ValidateLinearDirection(edge, "axis_edge_id");
                axisEntity = edge as IEntity;
                axisId = request.axis_edge_id;
            }
            else
            {
                axisEntity = GetCachedFace(doc, request.axis_face_id) as IEntity;
                axisId = request.axis_face_id;
            }

            doc.ClearSelection2(true);
            SelectPatternFeatures(doc, request.feature_names);
            SelectDirectionEntity(doc, axisEntity, 1, true);
        }

        private static IFeature CreateCircularPatternFeature(
            IModelDoc2 doc,
            CircularPatternRequest request)
        {
            var feature = doc.FeatureManager.FeatureCircularPattern4(
                request.count,
                request.spacing_deg * DegToRad,
                request.reverse,
                string.Empty,
                false,
                request.equal_spacing,
                false) as IFeature;
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "圆周阵列创建失败，请检查特征、旋转轴、角度和数量。",
                    "FeatureCircularPattern4 returned null.",
                    500);
            }

            return feature;
        }
    }
}
