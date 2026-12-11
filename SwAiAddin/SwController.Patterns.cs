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

        public object LinearPattern(LinearPatternRequest request)
        {
            ValidateLinearPatternRequest(request);
            var hasSecondDirection = request.count2 > 1;
            var doc = RequirePartDocument();
            SelectLinearPatternInputs(doc, request, hasSecondDirection);
            var feature = CreateLinearPatternFeature(doc, request, hasSecondDirection);
            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "feature_names", request.feature_names },
                { "direction_edge_id", request.direction_edge_id },
                { "count", request.count },
                { "spacing_mm", request.spacing_mm },
                { "direction_edge2_id", hasSecondDirection ? request.direction_edge2_id : 0 },
                { "count2", hasSecondDirection ? request.count2 : 1 },
                { "spacing2_mm", hasSecondDirection ? request.spacing2_mm : 0.0 },
                { "reverse1", request.reverse1 },
                { "reverse2", request.reverse2 },
                { "type", "linear_pattern" }
            };
        }

        public object CircularPattern(CircularPatternRequest request)
        {
            ValidateCircularPatternRequest(request);
            var hasEdgeAxis = request.axis_edge_id > 0;
            var doc = RequirePartDocument();
            SelectCircularPatternInputs(doc, request, hasEdgeAxis, out var axisId);
            var feature = CreateCircularPatternFeature(doc, request);
            InvalidateFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "feature_name", feature.Name },
                { "feature_names", request.feature_names },
                { "axis_edge_id", hasEdgeAxis ? request.axis_edge_id : 0 },
                { "axis_face_id", hasEdgeAxis ? 0 : request.axis_face_id },
                { "axis_id", axisId },
                { "count", request.count },
                { "spacing_deg", request.spacing_deg },
                { "reverse", request.reverse },
                { "equal_spacing", request.equal_spacing },
                { "type", "circular_pattern" }
            };
        }
    }
}
