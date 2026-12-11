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

        private static IFeature GetFeature(IModelDoc2 doc, string name)
        {
            var feature = ((IPartDoc)doc).FeatureByName(name) as IFeature;
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureNotFound,
                    "没有找到特征，请确认特征名来自当前模型。",
                    "feature_name=" + name,
                    400);
            }

            return feature;
        }

        private static IFeature GetLastFeature(IModelDoc2 doc)
        {
            var extension = doc.Extension;
            return extension == null ? null : extension.GetLastFeatureAdded() as IFeature;
        }

        private static IFeature GetLastSketchFeature(IModelDoc2 doc)
        {
            var last = GetLastFeature(doc);
            if (last != null &&
                string.Equals(last.GetTypeName2(), "ProfileFeature", StringComparison.Ordinal))
            {
                return last;
            }

            IFeature found = null;
            var feature = doc.FirstFeature() as IFeature;
            while (feature != null)
            {
                if (string.Equals(feature.GetTypeName2(), "ProfileFeature", StringComparison.Ordinal))
                {
                    found = feature;
                }

                feature = feature.GetNextFeature() as IFeature;
            }

            return found;
        }

    }
}
