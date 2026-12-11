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
        public object CloseSketch()
        {
            var doc = RequirePartDocument();
            GetActiveSketch(doc);
            doc.SketchManager.InsertSketch(true);

            var feature = GetLastSketchFeature(doc);
            if (feature == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "结束草图后没有找到草图特征。",
                    "No ProfileFeature found in the feature tree.",
                    500);
            }

            InvalidateFaceCache();
            return new Dictionary<string, object>
            {
                { "sketch_name", feature.Name },
                { "feature_name", feature.Name }
            };
        }
    }
}
