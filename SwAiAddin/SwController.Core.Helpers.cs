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
        private void InvalidateFaceCache(bool markExpired = true)
        {
            _faceCache.Clear();
            _faceCacheDocumentKey = null;
            _faceCacheExpired = markExpired;

            if (markExpired)
            {
                _edgeCache.Clear();
                _edgeCacheDocumentKey = null;
                _edgeCacheExpired = true;
            }
        }

        private void InvalidateEdgeCache(bool markExpired = true)
        {
            _edgeCache.Clear();
            _edgeCacheDocumentKey = null;
            _edgeCacheExpired = markExpired;
        }

        private void InvalidateAssemblyFaceCache(bool markExpired = true)
        {
            _assemblyFaceCache.Clear();
            _assemblyFaceCacheDocumentKey = null;
            _assemblyFaceCacheExpired = markExpired;
        }

        private static string DocumentKey(IModelDoc2 doc)
        {
            return (doc.GetPathName() ?? string.Empty) + "|" + (doc.GetTitle() ?? string.Empty);
        }

        private static string DocumentTypeName(int documentType)
        {
            if (documentType == (int)swDocumentTypes_e.swDocPART)
            {
                return "part";
            }

            if (documentType == (int)swDocumentTypes_e.swDocASSEMBLY)
            {
                return "assembly";
            }

            if (documentType == (int)swDocumentTypes_e.swDocDRAWING)
            {
                return "drawing";
            }

            return "other";
        }

        private static void ValidatePositive(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0.0)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    name + " 必须是大于 0 的有限数。",
                    name + "=" + value,
                    400);
            }
        }

        private static void ValidateFinite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    name + " 必须是有限数。",
                    name + "=" + value,
                    400);
            }
        }
    }
}
