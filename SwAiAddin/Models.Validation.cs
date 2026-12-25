using System.Collections.Generic;

namespace SwAiAddin
{
    internal sealed class InspectDimensionsRequest
    {
        public string component_name { get; set; }
    }

    internal sealed class SetDimensionRequest
    {
        public string dimension_name { get; set; }
        public double value { get; set; }
        public string component_name { get; set; }
    }

    internal sealed class SetComponentPoseRequest
    {
        public string component_name { get; set; }
        public double? x_mm { get; set; }
        public double? y_mm { get; set; }
        public double? z_mm { get; set; }
        public double rotation_x_deg { get; set; }
        public double rotation_y_deg { get; set; }
        public double rotation_z_deg { get; set; }
        public bool rebuild { get; set; } = true;
    }

    internal sealed class CheckModelRulesRequest
    {
        public double minimum_wall_mm { get; set; } = 0.0;
        public double minimum_hole_diameter_mm { get; set; } = 0.0;
        public double minimum_edge_distance_mm { get; set; } = 0.0;
        public int max_findings { get; set; } = 200;
    }

    internal sealed class InspectAssemblyConstraintsRequest
    {
        public bool include_mates { get; set; } = true;
        public bool include_components { get; set; } = true;
    }

}
