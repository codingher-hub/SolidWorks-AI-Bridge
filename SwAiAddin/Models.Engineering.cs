using System.Collections.Generic;

namespace SwAiAddin
{
    internal sealed class CreateReferencePlaneRequest
    {
        public string kind { get; set; } = "offset";
        public int base_plane_index { get; set; }
        public double offset_mm { get; set; }
        public double angle_deg { get; set; }
        public bool reverse { get; set; }
    }

    internal sealed class CreateReferencePointRequest
    {
        public string kind { get; set; } = "center_of_mass";
        public string reference_name { get; set; } = "";
    }

    internal sealed class CreateReferenceAxisRequest
    {
        public string kind { get; set; } = "edge";
        public List<int> edge_ids { get; set; }
        public int face_id { get; set; }
    }

    internal sealed class CreateCoordinateSystemRequest
    {
        public double origin_x_mm { get; set; }
        public double origin_y_mm { get; set; }
        public double origin_z_mm { get; set; }
        public List<double> x_axis { get; set; }
        public bool reverse_x { get; set; }
    }

    internal sealed class InspectCoordinateSystemsRequest
    {
        public string coordinate_system { get; set; } = "";
    }

    internal sealed class InspectCoordinatesRequest
    {
        public string coordinate_system { get; set; } = "";
        public double x_mm { get; set; }
        public double y_mm { get; set; }
        public double z_mm { get; set; }
        public bool to_global { get; set; } = true;
    }

    internal sealed class MaterialRequest
    {
        public string material_id { get; set; } = "";
        public string material_database { get; set; } = "";
        public string configuration { get; set; } = "";
        public bool apply_to_all_configurations { get; set; }
    }

    internal sealed class MaterialInspectionRequest
    {
        public string configuration { get; set; } = "";
    }

    internal sealed class GeometryPropertiesRequest
    {
        public string density_kg_m3 { get; set; } = "";
    }

    internal sealed class FeatureMutationRequest
    {
        public string feature_name { get; set; } = "";
    }

    internal sealed class RenameFeatureRequest
    {
        public string feature_name { get; set; } = "";
        public string new_name { get; set; } = "";
    }

    internal sealed class FeatureStateRequest
    {
        public string feature_name { get; set; } = "";
        public bool suppressed { get; set; }
        public string configuration { get; set; } = "";
    }

    internal sealed class EditAssemblyMateRequest
    {
        public string mate_name { get; set; } = "";
        public double distance_mm { get; set; }
        public double angle_deg { get; set; }
        public bool? set_flip { get; set; }
    }

}
