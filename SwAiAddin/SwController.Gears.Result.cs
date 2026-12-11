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
        private static Dictionary<string, object> BuildGearResult(
            CreateSpurGearRequest request,
            SpurGearGeometry geometry,
            string featureName,
            int profileEntityCount)
        {
            return new Dictionary<string, object>
            {
                { "feature_name", featureName },
                { "gear_type", "standard_external_spur_involute" },
                { "module_mm", request.module_mm },
                { "teeth", request.teeth },
                { "pressure_angle_deg", request.pressure_angle_deg },
                { "face_width_mm", request.face_width_mm },
                { "bore_diameter_mm", request.bore_diameter_mm },
                { "pitch_diameter_mm", Round(2.0 * geometry.PitchRadiusMm) },
                { "base_diameter_mm", Round(2.0 * geometry.BaseRadiusMm) },
                { "outside_diameter_mm", Round(2.0 * geometry.OutsideRadiusMm) },
                { "root_diameter_mm", Round(2.0 * geometry.RootRadiusMm) },
                { "profile_entity_count", profileEntityCount },
                { "minimum_teeth_without_undercut", geometry.MinimumTeethWithoutUndercut },
                { "undercut_risk", request.teeth < geometry.MinimumTeethWithoutUndercut },
                { "coordinate_system", "global_origin_center" },
                { "status", "review_required" }
            };
        }
    }
}
