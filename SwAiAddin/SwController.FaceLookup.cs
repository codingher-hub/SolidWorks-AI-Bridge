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

        private static IFace2 FindTopPlanarFace(IModelDoc2 doc)
        {
            var bodies = ((IPartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            IFace2 bestFace = null;
            var bestHeight = double.MinValue;
            if (bodies != null)
            {
                foreach (var bodyObject in bodies)
                {
                    var body = bodyObject as IBody2;
                    var faces = body == null ? null : body.GetFaces() as object[];
                    if (faces == null)
                    {
                        continue;
                    }

                    foreach (var faceObject in faces)
                    {
                        var face = faceObject as IFace2;
                        if (IsUpwardPlanarFace(face, out var box) && box[4] > bestHeight)
                        {
                            bestHeight = box[4];
                            bestFace = face;
                        }
                    }
                }
            }

            if (bestFace == null)
            {
                throw new ApiException(
                    ErrorCodes.FaceNotFound,
                    "没有找到底板顶面。",
                    "No upward planar face was found.",
                    500);
            }

            return bestFace;
        }

        private static bool IsUpwardPlanarFace(IFace2 face, out double[] box)
        {
            box = face == null ? null : face.GetBox() as double[];
            var surface = face == null ? null : face.GetSurface() as ISurface;
            var normal = face == null ? null : face.Normal as double[];
            return surface != null && surface.IsPlane() &&
                normal != null && normal.Length >= 3 &&
                box != null && box.Length >= 6 &&
                normal[1] >= 0.99;
        }

        private void ThrowFaceLookupError(IModelDoc2 doc, int faceId)
        {
            if (_faceCacheExpired ||
                (!string.IsNullOrEmpty(_faceCacheDocumentKey) &&
                 _faceCacheDocumentKey != DocumentKey(doc)))
            {
                throw new ApiException(
                    ErrorCodes.FaceIdExpired,
                    "面编号已经失效，请重新扫描模型后再操作。",
                    "The face topology cache was invalidated.",
                    400);
            }

            throw new ApiException(
                ErrorCodes.FaceNotFound,
                "没有找到这个面，请重新扫描模型后再操作。",
                "face_id=" + faceId,
                400);
        }

        private IFace2 GetCachedFace(IModelDoc2 doc, int faceId)
        {
            if (!_faceCache.TryGetValue(faceId, out var face))
            {
                ThrowFaceLookupError(doc, faceId);
            }

            if (_faceCacheDocumentKey != DocumentKey(doc))
            {
                InvalidateFaceCache();
                throw new ApiException(
                    ErrorCodes.FaceIdExpired,
                    "面编号已经失效，请重新扫描模型后再操作。",
                    "The active document no longer matches the face cache.",
                    400);
            }

            return face;
        }

        private static IFace2 FindMatchingPlanarFace(
            IModelDoc2 doc,
            double[] planeNormal,
            double[] planePoint)
        {
            if (planeNormal == null || planeNormal.Length < 3 ||
                planePoint == null || planePoint.Length < 3)
            {
                return null;
            }

            var targetD = Dot(planeNormal, planePoint);
            var bodies = ((IPartDoc)doc).GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            IFace2 bestFace = null;
            var bestArea = -1.0;
            if (bodies == null)
            {
                return null;
            }

            foreach (var bodyObject in bodies)
            {
                var body = bodyObject as IBody2;
                var faces = body == null ? null : body.GetFaces() as object[];
                if (faces == null)
                {
                    continue;
                }

                foreach (var faceObject in faces)
                {
                    var face = faceObject as IFace2;
                    if (TryMatchPlanarFace(face, planeNormal, targetD, out var area) &&
                        area > bestArea)
                    {
                        bestArea = area;
                        bestFace = face;
                    }
                }
            }

            return bestFace;
        }

        private static bool TryMatchPlanarFace(
            IFace2 face,
            double[] planeNormal,
            double targetD,
            out double area)
        {
            area = 0.0;
            var surface = face == null ? null : face.GetSurface() as ISurface;
            var normal = face == null ? null : face.Normal as double[];
            var box = face == null ? null : face.GetBox() as double[];
            if (surface == null || !surface.IsPlane() ||
                normal == null || normal.Length < 3 ||
                box == null || box.Length < 6)
            {
                return false;
            }

            var alignment = Dot(normal, planeNormal);
            if (Math.Abs(alignment) < 0.999)
            {
                return false;
            }

            var center = new[]
            {
                (box[0] + box[3]) / 2.0,
                (box[1] + box[4]) / 2.0,
                (box[2] + box[5]) / 2.0
            };
            var expectedD = alignment > 0.0 ? targetD : -targetD;
            if (Math.Abs(Dot(normal, center) - expectedD) > 1e-5)
            {
                return false;
            }

            area = face.GetArea();
            return true;
        }

        private static double Dot(double[] first, double[] second)
        {
            return first[0] * second[0] + first[1] * second[1] + first[2] * second[2];
        }

        private void SelectFaces(IModelDoc2 doc, List<int> faceIds)
        {
            doc.ClearSelection2(true);
            if (faceIds == null || faceIds.Count == 0)
            {
                return;
            }

            var append = false;
            foreach (var faceId in faceIds)
            {
                var face = GetCachedFace(doc, faceId);
                var entity = face as IEntity;
                if (entity == null || !entity.Select4(append, null))
                {
                    throw new ApiException(
                        ErrorCodes.SelectionFailed,
                        "选择实体面失败，请重新扫描模型。",
                        "IEntity.Select4 returned false for face_id=" + faceId,
                        400);
                }

                append = true;
            }
        }

    }
}
