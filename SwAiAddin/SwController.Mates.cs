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

        public object AddAssemblyMate(AssemblyMateRequest request)
        {
            ValidateMateFaceIds(request.face_id1, request.face_id2);
            ResolveMateParameters(
                request,
                out var mateType,
                out var align,
                out var distanceM,
                out var angleRad);

            var doc = RequireAssemblyDocument();
            var first = GetCachedAssemblyFace(doc, request.face_id1);
            var second = GetCachedAssemblyFace(doc, request.face_id2);
            SelectMateFaces(doc, first, second);
            var mate = AddMateFeature(
                (IAssemblyDoc)doc,
                mateType,
                align,
                request.flip,
                distanceM,
                angleRad,
                out var errorStatus);

            InvalidateAssemblyFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return BuildMateResult(request, mate, first, second, mateType, errorStatus);
        }

        private static void SelectMateFaces(
            IModelDoc2 doc,
            AssemblyFaceEntry first,
            AssemblyFaceEntry second)
        {
            var selectionManager = doc.SelectionManager as ISelectionMgr;
            var selectData = CreateMateSelectData(selectionManager);
            doc.ClearSelection2(true);
            selectData.Mark = 1;
            var firstEntity = first.Face as IEntity;
            var secondEntity = second.Face as IEntity;
            if (firstEntity == null || secondEntity == null)
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "装配面无法转换为可选实体。",
                    "Face does not implement IEntity.",
                    400);
            }

            if (!firstEntity.Select4(false, selectData))
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "选择第一个装配面失败，请重新扫描。",
                    "First face Select4 returned false.",
                    400);
            }

            var secondSelectData = selectionManager.CreateSelectData();
            secondSelectData.Mark = 1;
            if (!secondEntity.Select4(true, secondSelectData))
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "选择第二个装配面失败，请重新扫描。",
                    "Second face Select4 returned false.",
                    400);
            }
        }

        private static IFeature AddMateFeature(
            IAssemblyDoc assembly,
            int mateType,
            int align,
            bool flip,
            double distanceM,
            double angleRad,
            out int errorStatus)
        {
            errorStatus = 0;
            IFeature mate;
            try
            {
                mate = assembly.AddMate5(
                    mateType,
                    align,
                    flip,
                    distanceM,
                    0.0,
                    0.0,
                    0.0,
                    0.0,
                    angleRad,
                    0.0,
                    0.0,
                    false,
                    false,
                    0,
                    out errorStatus) as IFeature;
            }
            catch (COMException ex)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "装配配合创建失败，请检查所选面是否适合这种配合。",
                    ex.ToString(),
                    500);
            }

            if (mate == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "装配配合创建失败，请检查所选面、对齐方向和距离。",
                    "AddMate5 returned null, error_status=" + errorStatus,
                    500);
            }

            return mate;
        }

        private static Dictionary<string, object> BuildMateResult(
            AssemblyMateRequest request,
            IFeature mate,
            AssemblyFaceEntry first,
            AssemblyFaceEntry second,
            int mateType,
            int errorStatus)
        {
            return new Dictionary<string, object>
            {
                { "mate_name", mate.Name },
                { "mate_type", request.mate_type },
                { "align", request.align },
                { "face_id1", request.face_id1 },
                { "face_id2", request.face_id2 },
                { "component1", first.ComponentName },
                { "component2", second.ComponentName },
                { "distance_mm", mateType == (int)swMateType_e.swMateDISTANCE ? request.distance_mm : 0.0 },
                { "angle_deg", mateType == (int)swMateType_e.swMateANGLE ? request.angle_deg : 0.0 },
                { "error_status", errorStatus }
            };
        }

    }
}
