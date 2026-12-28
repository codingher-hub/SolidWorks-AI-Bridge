using System.Collections.Generic;

namespace SwAiAddin
{
    internal sealed class CreateSimulationStudyRequest
    {
        public string study_name { get; set; }
        public string study_type { get; set; } = "static";
    }

    internal sealed class AssignSimulationMaterialRequest
    {
        public string study_name { get; set; }
        public string material_name { get; set; }
        public string library_path { get; set; } = "solidworks materials";
    }

    internal sealed class AddSimulationRestraintRequest
    {
        public string study_name { get; set; }
        public List<int> face_ids { get; set; }
        public string restraint_type { get; set; } = "fixed";
    }

    internal sealed class AddSimulationForceRequest
    {
        public string study_name { get; set; }
        public List<int> face_ids { get; set; }
        public double magnitude_n { get; set; }
        public string direction { get; set; } = "normal";
        public bool reverse { get; set; }
    }

    internal sealed class AddSimulationGlobalForceRequest
    {
        public string study_name { get; set; }
        public List<int> face_ids { get; set; }
        public double force_x_n { get; set; }
        public double force_y_n { get; set; }
        public double force_z_n { get; set; }
    }

    internal sealed class AddSimulationPressureRequest
    {
        public string study_name { get; set; }
        public List<int> face_ids { get; set; }
        public double pressure_mpa { get; set; }
        public string direction { get; set; } = "normal";
        public bool reverse { get; set; }
    }

    internal sealed class CreateSimulationMeshRequest
    {
        public string study_name { get; set; }
        public double element_size_mm { get; set; }
        public double tolerance_mm { get; set; }
    }

    internal sealed class RunSimulationStudyRequest
    {
        public string study_name { get; set; }
    }

    internal sealed class GetSimulationResultsRequest
    {
        public string study_name { get; set; }
        public int step { get; set; } = 1;
        public string stress_component { get; set; } = "von_mises";
        public string displacement_component { get; set; } = "resultant";
    }
}
