using System.Collections.Generic;

namespace SwAiAddin
{
    internal sealed class RenameDimensionRequest
    {
        public string dimension_name { get; set; } = "";
        public string new_name { get; set; } = "";
        public string component_name { get; set; } = "";
    }

    internal sealed class EngineeringConfigurationRequest
    {
        public string name { get; set; } = "";
        public string base_configuration { get; set; } = "";
        public string comment { get; set; } = "";
        public bool activate { get; set; }
    }

    internal sealed class EngineeringConfigurationListRequest
    {
        public string document_name { get; set; } = "";
        public bool include_mass_properties { get; set; }
    }
}
