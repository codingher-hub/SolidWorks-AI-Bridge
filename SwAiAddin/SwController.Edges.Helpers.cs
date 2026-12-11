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
        private static int CountAdjacentFaces(IEdge edge)
        {
            var faces = edge.GetTwoAdjacentFaces2() as object[];
            if (faces == null)
            {
                return 0;
            }

            var count = 0;
            foreach (var faceObject in faces)
            {
                if (faceObject as IFace2 != null)
                {
                    count++;
                }
            }

            return count;
        }

        private static double[] ToPointMm(double[] point)
        {
            if (point == null || point.Length < 3)
            {
                return null;
            }

            return new[]
            {
                Round(point[0] * MToMm),
                Round(point[1] * MToMm),
                Round(point[2] * MToMm)
            };
        }

        private static void ValidateEdgeIds(List<int> edgeIds)
        {
            if (edgeIds == null || edgeIds.Count < 1 || edgeIds.Count > 50)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "edge_ids 数量必须在 1 到 50 之间。",
                    "edge_ids=" + (edgeIds == null ? "null" : edgeIds.Count.ToString()),
                    400);
            }

            var seen = new HashSet<int>();
            foreach (var edgeId in edgeIds)
            {
                if (edgeId < 1)
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "edge_id 必须是正整数。",
                        "edge_id=" + edgeId,
                        400);
                }

                if (!seen.Add(edgeId))
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "edge_ids 中不能有重复编号。",
                        "edge_id=" + edgeId,
                        400);
                }
            }
        }

        private IEdge GetCachedEdge(IModelDoc2 doc, int edgeId)
        {
            if (_edgeCacheExpired ||
                (!string.IsNullOrEmpty(_edgeCacheDocumentKey) &&
                 _edgeCacheDocumentKey != DocumentKey(doc)))
            {
                throw new ApiException(
                    ErrorCodes.EdgeIdExpired,
                    "边编号已经失效，请重新扫描模型后再操作。",
                    "The edge topology cache was invalidated.",
                    400);
            }

            if (!_edgeCache.TryGetValue(edgeId, out var edge))
            {
                ThrowEdgeLookupError(doc, edgeId);
            }

            return edge;
        }

        private void SelectEdges(IModelDoc2 doc, List<int> edgeIds)
        {
            if (_edgeCacheExpired ||
                (!string.IsNullOrEmpty(_edgeCacheDocumentKey) &&
                 _edgeCacheDocumentKey != DocumentKey(doc)))
            {
                throw new ApiException(
                    ErrorCodes.EdgeIdExpired,
                    "边编号已经失效，请重新扫描模型后再操作。",
                    "The edge topology cache was invalidated.",
                    400);
            }

            doc.ClearSelection2(true);
            var append = false;

            foreach (var edgeId in edgeIds)
            {
                if (!_edgeCache.TryGetValue(edgeId, out var edge))
                {
                    ThrowEdgeLookupError(doc, edgeId);
                }

                var entity = edge as IEntity;
                if (entity == null || !entity.Select4(append, null))
                {
                    throw new ApiException(
                        ErrorCodes.SelectionFailed,
                        "选择实体边失败，请重新扫描模型。",
                        "IEntity.Select4 returned false for edge_id=" + edgeId,
                        400);
                }

                append = true;
            }
        }

        private void ThrowEdgeLookupError(IModelDoc2 doc, int edgeId)
        {
            if (_edgeCacheExpired ||
                (!string.IsNullOrEmpty(_edgeCacheDocumentKey) &&
                 _edgeCacheDocumentKey != DocumentKey(doc)))
            {
                throw new ApiException(
                    ErrorCodes.EdgeIdExpired,
                    "边编号已经失效，请重新扫描模型后再操作。",
                    "The edge topology cache was invalidated.",
                    400);
            }

            throw new ApiException(
                ErrorCodes.EdgeNotFound,
                "没有找到这条边，请重新扫描模型后再操作。",
                "edge_id=" + edgeId,
                400);
        }
    }
}
