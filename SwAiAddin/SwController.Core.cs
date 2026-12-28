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
        private const double MmToM = 0.001;
        private const double MToMm = 1000.0;
        private const double M2ToMm2 = 1000000.0;
        private const double MpaToPa = 1000000.0;
        private const double DegToRad = Math.PI / 180.0;

        private readonly ISldWorks _swApp;
        private readonly Dictionary<int, IFace2> _faceCache = new Dictionary<int, IFace2>();
        private readonly Dictionary<int, IEdge> _edgeCache = new Dictionary<int, IEdge>();
        private readonly Dictionary<int, AssemblyFaceEntry> _assemblyFaceCache =
            new Dictionary<int, AssemblyFaceEntry>();
        private string _faceCacheDocumentKey;
        private string _edgeCacheDocumentKey;
        private string _assemblyFaceCacheDocumentKey;
        private bool _faceCacheExpired;
        private bool _edgeCacheExpired;
        private bool _assemblyFaceCacheExpired;

        public SwController(ISldWorks swApp)
        {
            _swApp = swApp ?? throw new ArgumentNullException(nameof(swApp));
        }

        private sealed class AssemblyFaceEntry
        {
            public IComponent2 Component { get; set; }
            public IFace2 Face { get; set; }
            public string ComponentName { get; set; }
        }

        public object GetStatus()
        {
            var doc = _swApp.ActiveDoc as IModelDoc2;
            var result = new Dictionary<string, object>
            {
                { "connected", true },
                { "has_active_document", doc != null }
            };

            if (doc != null)
            {
                result["document_title"] = doc.GetTitle();
                result["document_path"] = doc.GetPathName();
                result["document_type"] = DocumentTypeName(doc.GetType());
                result["face_cache_document"] = _faceCacheDocumentKey;
                result["cached_face_count"] = _faceCache.Count;
                result["face_cache_expired"] = _faceCacheExpired;
                result["edge_cache_document"] = _edgeCacheDocumentKey;
                result["cached_edge_count"] = _edgeCache.Count;
                result["edge_cache_expired"] = _edgeCacheExpired;
                result["assembly_face_cache_document"] = _assemblyFaceCacheDocumentKey;
                result["cached_assembly_face_count"] = _assemblyFaceCache.Count;
                result["assembly_face_cache_expired"] = _assemblyFaceCacheExpired;
            }

            return result;
        }

        private IModelDoc2 RequireActiveDocument()
        {
            var doc = _swApp.ActiveDoc as IModelDoc2;
            if (doc == null)
            {
                throw new ApiException(
                    ErrorCodes.NoActiveDocument,
                    "当前没有打开的 SolidWorks 文档，请先新建或打开零件。",
                    "ISldWorks.ActiveDoc is null.",
                    400);
            }

            return doc;
        }

        private IModelDoc2 RequirePartDocument()
        {
            var doc = RequireActiveDocument();
            if (doc.GetType() != (int)swDocumentTypes_e.swDocPART)
            {
                throw new ApiException(
                    ErrorCodes.UnsupportedDocument,
                    "当前文档不是零件，请切换到零件文档。",
                    "document_type=" + DocumentTypeName(doc.GetType()),
                    400);
            }

            return doc;
        }

        private IModelDoc2 RequireAssemblyDocument()
        {
            var doc = RequireActiveDocument();
            if (doc.GetType() != (int)swDocumentTypes_e.swDocASSEMBLY)
            {
                throw new ApiException(
                    ErrorCodes.UnsupportedDocument,
                    "当前文档不是装配体，请切换到装配体文档。",
                    "document_type=" + DocumentTypeName(doc.GetType()),
                    400);
            }

            return doc;
        }

        private static void SelectDefaultPlane(IModelDoc2 doc, int planeIndex, int mark = 0)
        {
            doc.ClearSelection2(true);
            var feature = doc.FirstFeature() as IFeature;
            var count = 0;

            while (feature != null)
            {
                if (string.Equals(feature.GetTypeName2(), "RefPlane", StringComparison.Ordinal))
                {
                    if (count == planeIndex)
                    {
                        if (!feature.Select2(false, mark))
                        {
                            throw new ApiException(
                                ErrorCodes.SelectionFailed,
                                "选择默认基准面失败。",
                                "IFeature.Select2 returned false.",
                                500);
                        }

                        return;
                    }

                    count++;
                }

                feature = feature.GetNextFeature() as IFeature;
            }

            throw new ApiException(
                ErrorCodes.PlaneNotFound,
                "没有找到需要的默认基准面。",
                "RefPlane index=" + planeIndex,
                400);
        }

        private static double Round(double value)
        {
            return Math.Round(value, 3);
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex)
            {
                AddinLog.Error("Failed to delete temporary file: " + path, ex);
            }
        }

    }
}
