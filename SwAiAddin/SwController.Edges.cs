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

        public object InspectEdges()
        {
            var doc = RequirePartDocument();
            InvalidateEdgeCache(false);
            _edgeCacheDocumentKey = DocumentKey(doc);
            var bodies = ((IPartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            var edges = new List<EdgeInfo>();
            var edgeId = 1;
            var bodyId = 1;
            if (bodies != null)
            {
                foreach (var bodyObject in bodies)
                {
                    var body = bodyObject as IBody2;
                    if (body != null)
                    {
                        CollectBodyEdges(body, bodyId, ref edgeId, edges);
                    }

                    bodyId++;
                }
            }

            return new Dictionary<string, object>
            {
                { "document_title", doc.GetTitle() },
                { "total_edges", edges.Count },
                { "edges", edges }
            };
        }

        private void CollectBodyEdges(
            IBody2 body,
            int bodyId,
            ref int edgeId,
            List<EdgeInfo> edges)
        {
            var edgeObjects = body.GetEdges() as object[];
            if (edgeObjects == null)
            {
                return;
            }

            foreach (var edgeObject in edgeObjects)
            {
                var edge = edgeObject as IEdge;
                if (edge == null)
                {
                    continue;
                }

                _edgeCache.Add(edgeId, edge);
                edges.Add(BuildEdgeInfo(edge, edgeId, bodyId));
                edgeId++;
            }
        }

        public object FilletEdges(FilletEdgesRequest request)
        {
            ValidateEdgeIds(request.edge_ids);
            ValidatePositive(request.radius_mm, "radius_mm");

            var doc = RequirePartDocument();
            SelectEdges(doc, request.edge_ids);

            var feature = doc.FeatureManager.FeatureFillet3(
                (int)swFeatureFilletOptions_e.swFeatureFilletUniformRadius,
                request.radius_mm * MmToM,
                0.0,
                0.0,
                (int)swFeatureFilletType_e.swFeatureFilletType_Simple,
                (int)swFilletOverFlowType_e.swFilletOverFlowType_Default,
                0,
                null,
                null,
                null,
                null,
                null,
                null,
                null) as IFeature;

            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "圆角创建失败，请检查圆角半径和所选边。",
                    "FeatureFillet3 returned null.",
                    500);
            }

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);

            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "edge_count", request.edge_ids.Count },
                { "edge_ids", request.edge_ids },
                { "radius_mm", request.radius_mm }
            };
        }

        public object ChamferEdges(ChamferEdgesRequest request)
        {
            ValidateEdgeIds(request.edge_ids);
            ValidatePositive(request.distance_mm, "distance_mm");
            ValidateFinite(request.angle_deg, "angle_deg");
            if (request.angle_deg <= 0.0 || request.angle_deg >= 90.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "angle_deg 必须大于 0 并小于 90 度。",
                    "angle_deg=" + request.angle_deg,
                    400);
            }

            var doc = RequirePartDocument();
            SelectEdges(doc, request.edge_ids);

            var feature = doc.FeatureManager.InsertFeatureChamfer(
                0,
                (int)swChamferType_e.swChamferAngleDistance,
                request.distance_mm * MmToM,
                request.angle_deg * DegToRad,
                0.0,
                0.0,
                0.0,
                0.0) as IFeature;

            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "倒角创建失败，请检查倒角距离、角度和所选边。",
                    "InsertFeatureChamfer returned null.",
                    500);
            }

            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);

            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "edge_count", request.edge_ids.Count },
                { "edge_ids", request.edge_ids },
                { "distance_mm", request.distance_mm },
                { "angle_deg", request.angle_deg }
            };
        }

    }
}
