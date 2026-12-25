using System.Collections.Generic;

namespace SwAiAddin
{
    internal sealed class CreateDrawingViewsRequest
    {
        public string model_path { get; set; }
        public string projection { get; set; } = "first_angle";
        public double scale_numerator { get; set; } = 1.0;
        public double scale_denominator { get; set; } = 1.0;
        public string layout { get; set; } = "three_views";
        public string view_orientation { get; set; } = "front";
        public double view_x_mm { get; set; } = 0.0;
        public double view_y_mm { get; set; } = 0.0;
        public double view_rotation_deg { get; set; } = 0.0;
        public double section_offset_mm { get; set; } = 0.0;
        public bool section_full_section { get; set; }
        public double detail_center_x_mm { get; set; }
        public double detail_center_y_mm { get; set; }
        public double detail_magnification { get; set; } = 2.0;
        public bool normalize_units { get; set; } = true;
    }

    internal sealed class InspectDrawingRequest
    {
        public string view_name { get; set; }
    }

    internal sealed class InsertDrawingDimensionsRequest
    {
        public string view_name { get; set; }
        public int option { get; set; }
        public bool insert_dimension_items { get; set; } = true;
        public bool insert_model_annotations { get; set; }
        public bool include_notes { get; set; } = true;
        public bool include_balloons { get; set; } = true;
    }

    internal sealed class InsertDrawingAnnotationRequest
    {
        public string sheet_name { get; set; }
        public string view_name { get; set; }
        public string kind { get; set; } = "note";
        public string text { get; set; }
        public double x_mm { get; set; } = 10.0;
        public double y_mm { get; set; } = 10.0;
        public double height_mm { get; set; } = 5.0;
        public double angle_deg { get; set; }
        public string balloon_style { get; set; } = "circular";
    }

    internal sealed class InsertBomRequest
    {
        public string sheet_name { get; set; }
        public string view_name { get; set; }
        public double x_mm { get; set; } = 20.0;
        public double y_mm { get; set; } = 20.0;
        public int table_anchor { get; set; }
        public string bom_template { get; set; }
        public string detail_level { get; set; } = "parts_only";
        public bool include_hidden_components { get; set; }
        public bool keep_linked { get; set; } = true;
        public bool normalize_units { get; set; } = true;
    }

    internal sealed class InsertBomBalloonsRequest
    {
        public string sheet_name { get; set; }
        public string view_name { get; set; }
        public string layout { get; set; } = "square";
        public string style { get; set; } = "circular";
        public string upper_text { get; set; } = "item_number";
        public int start_number { get; set; } = 1;
        public bool ignore_same_item { get; set; } = true;
        public bool magnetic_line { get; set; }
    }

    internal sealed class ExportDrawingDxfRequest
    {
        public string output_path { get; set; }
        public bool overwrite { get; set; }
    }

    internal sealed class ExportManufacturingRequest
    {
        public string target { get; set; }
        public string format { get; set; }
        public string output_path { get; set; }
        public bool overwrite { get; set; }
        public bool export_as_single_body { get; set; }
        public bool export_all_assemblies { get; set; }
        public string projection { get; set; } = "first_angle";
        public bool export_outline_in_bom_order { get; set; }
    }
}
