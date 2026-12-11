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
        private static void ValidateMateFaceIds(int faceId1, int faceId2)
        {
            if (faceId1 < 1 || faceId2 < 1)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "face_id1 和 face_id2 必须是正整数。",
                    "face_id1=" + faceId1 + " face_id2=" + faceId2,
                    400);
            }

            if (faceId1 == faceId2)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "face_id1 和 face_id2 不能相同。",
                    "face_id=" + faceId1,
                    400);
            }
        }

        private static void ResolveMateParameters(
            AssemblyMateRequest request,
            out int mateType,
            out int align,
            out double distanceM,
            out double angleRad)
        {
            mateType = MapMateType(request.mate_type);
            align = MapMateAlign(request.align);
            distanceM = 0.0;
            angleRad = 0.0;

            if (mateType == (int)swMateType_e.swMateDISTANCE)
            {
                ValidatePositive(request.distance_mm, "distance_mm");
                distanceM = request.distance_mm * MmToM;
            }

            if (mateType == (int)swMateType_e.swMateANGLE)
            {
                ValidatePositive(request.angle_deg, "angle_deg");
                angleRad = request.angle_deg * DegToRad;
            }
        }

        private AssemblyFaceEntry GetCachedAssemblyFace(IModelDoc2 doc, int faceId)
        {
            if (_assemblyFaceCacheExpired ||
                (!string.IsNullOrEmpty(_assemblyFaceCacheDocumentKey) &&
                 _assemblyFaceCacheDocumentKey != DocumentKey(doc)))
            {
                throw new ApiException(
                    ErrorCodes.FaceIdExpired,
                    "装配面编号已经失效，请重新扫描装配体后再操作。",
                    "The assembly face cache was invalidated.",
                    400);
            }

            if (!_assemblyFaceCache.TryGetValue(faceId, out var entry))
            {
                throw new ApiException(
                    ErrorCodes.FaceNotFound,
                    "没有找到装配面，请重新扫描装配体后再操作。",
                    "face_id=" + faceId,
                    400);
            }

            return entry;
        }

        private static SelectData CreateMateSelectData(ISelectionMgr selectionManager)
        {
            var selectData = selectionManager == null
                ? null
                : selectionManager.CreateSelectData();
            if (selectData == null)
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "无法准备装配配合的选择数据。",
                    "CreateSelectData returned null.",
                    400);
            }

            return selectData;
        }
    }
}
