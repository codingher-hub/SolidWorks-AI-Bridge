using System;
using System.Collections.Generic;

namespace SwAiAddin
{
    internal static class ErrorCodes
    {
        public const string InvalidArgument = "INVALID_ARGUMENT";
        public const string NoActiveDocument = "NO_ACTIVE_DOCUMENT";
        public const string DocumentNotFound = "DOCUMENT_NOT_FOUND";
        public const string DocumentNotSaved = "DOCUMENT_NOT_SAVED";
        public const string UnsupportedDocument = "UNSUPPORTED_DOCUMENT";
        public const string PlaneNotFound = "PLANE_NOT_FOUND";
        public const string FaceNotFound = "FACE_NOT_FOUND";
        public const string FaceIdExpired = "FACE_ID_EXPIRED";
        public const string EdgeNotFound = "EDGE_NOT_FOUND";
        public const string EdgeIdExpired = "EDGE_ID_EXPIRED";
        public const string FeatureNotFound = "FEATURE_NOT_FOUND";
        public const string NoActiveSketch = "NO_ACTIVE_SKETCH";
        public const string AssemblyNotSaved = "ASSEMBLY_NOT_SAVED";
        public const string SelectionFailed = "SELECTION_FAILED";
        public const string FeatureCreateFailed = "FEATURE_CREATE_FAILED";
        public const string CaptureFailed = "CAPTURE_FAILED";
        public const string SolidWorksBusy = "SOLIDWORKS_BUSY";
        public const string UnknownEndpoint = "UNKNOWN_ENDPOINT";
        public const string InternalError = "INTERNAL_ERROR";
        public const string ReferenceNotFound = "REFERENCE_NOT_FOUND";
        public const string MaterialNotFound = "MATERIAL_NOT_FOUND";
        public const string FeatureMutationFailed = "FEATURE_MUTATION_FAILED";
        public const string SimulationUnavailable = "SIMULATION_UNAVAILABLE";
        public const string SimulationStudyExists = "SIMULATION_STUDY_EXISTS";
        public const string SimulationStudyNotFound = "SIMULATION_STUDY_NOT_FOUND";
        public const string SimulationSetupFailed = "SIMULATION_SETUP_FAILED";
        public const string SimulationMeshFailed = "SIMULATION_MESH_FAILED";
        public const string SimulationSolveFailed = "SIMULATION_SOLVE_FAILED";
        public const string SimulationResultsUnavailable = "SIMULATION_RESULTS_UNAVAILABLE";
    }

    internal sealed class ApiException : Exception
    {
        public ApiException(string code, string message, string detail, int statusCode)
            : base(message)
        {
            Code = code;
            Detail = detail;
            StatusCode = statusCode;
        }

        public string Code { get; }
        public string Detail { get; }
        public int StatusCode { get; }
    }

    internal sealed class ApiErrorInfo
    {
        public string code { get; set; }
        public string message { get; set; }
        public string detail { get; set; }
    }

    internal sealed class ApiResponse
    {
        public bool ok { get; set; }
        public object data { get; set; }
        public ApiErrorInfo error { get; set; }

        public static ApiResponse Success(object data)
        {
            return new ApiResponse { ok = true, data = data };
        }

        public static ApiResponse Failure(string code, string message, string detail)
        {
            return new ApiResponse
            {
                ok = false,
                error = new ApiErrorInfo { code = code, message = message, detail = detail }
            };
        }
    }

    internal sealed class CreateBoxRequest
    {
        public double length_mm { get; set; }
        public double width_mm { get; set; }
        public double height_mm { get; set; }
    }

    internal sealed class CreateSpurGearRequest
    {
        public double module_mm { get; set; }
        public int teeth { get; set; }
        public double pressure_angle_deg { get; set; }
        public double face_width_mm { get; set; }
        public double bore_diameter_mm { get; set; }
    }

    internal sealed class CreatePlateRequest
    {
        public double length_mm { get; set; }
        public double width_mm { get; set; }
        public double thickness_mm { get; set; }
        public double corner_radius_mm { get; set; }
    }

    internal sealed class CreateMountingPlateRequest
    {
        public double length_mm { get; set; }
        public double width_mm { get; set; }
        public double thickness_mm { get; set; }
        public double corner_radius_mm { get; set; }
        public double hole_diameter_mm { get; set; }
        public double hole_inset_mm { get; set; }
        public bool through_all { get; set; }
    }

    internal sealed class HoleCenter
    {
        public double x_mm { get; set; }
        public double y_mm { get; set; }
        public double z_mm { get; set; }
    }

    internal sealed class CutCirclesRequest
    {
        public int face_id { get; set; }
        public double diameter_mm { get; set; }
        public List<HoleCenter> holes { get; set; }
        public bool through_all { get; set; }
        public double depth_mm { get; set; }
        public bool reverse { get; set; }
    }

    internal sealed class InspectModelRequest
    {
        public double density_kg_m3 { get; set; } = 7850.0;
    }

    internal sealed class FilletEdgesRequest
    {
        public List<int> edge_ids { get; set; }
        public double radius_mm { get; set; }
    }

    internal sealed class ChamferEdgesRequest
    {
        public List<int> edge_ids { get; set; }
        public double distance_mm { get; set; }
        public double angle_deg { get; set; } = 45.0;
    }

    internal sealed class ExtrudeCircleRequest
    {
        public int face_id { get; set; }
        public double center_x_mm { get; set; }
        public double center_y_mm { get; set; }
        public double center_z_mm { get; set; }
        public double radius_mm { get; set; }
        public double depth_mm { get; set; }
        public bool is_cut { get; set; }
        public bool reverse { get; set; }
    }

    internal sealed class ExtrudeRectangleRequest
    {
        public int face_id { get; set; }
        public double center_x_mm { get; set; }
        public double center_y_mm { get; set; }
        public double center_z_mm { get; set; }
        public double length_mm { get; set; }
        public double width_mm { get; set; }
        public double depth_mm { get; set; }
        public bool is_cut { get; set; }
        public bool reverse { get; set; }
    }

    internal sealed class CounterboreHolesRequest
    {
        public int face_id { get; set; }
        public double hole_diameter_mm { get; set; }
        public double counterbore_diameter_mm { get; set; }
        public double counterbore_depth_mm { get; set; }
        public List<HoleCenter> holes { get; set; }
        public bool through_all { get; set; } = true;
        public double hole_depth_mm { get; set; }
    }

    internal sealed class LinearPatternRequest
    {
        public List<string> feature_names { get; set; }
        public int direction_edge_id { get; set; }
        public int count { get; set; }
        public double spacing_mm { get; set; }
        public int direction_edge2_id { get; set; }
        public int count2 { get; set; } = 1;
        public double spacing2_mm { get; set; }
        public bool reverse1 { get; set; }
        public bool reverse2 { get; set; }
    }

    internal sealed class CircularPatternRequest
    {
        public List<string> feature_names { get; set; }
        public int axis_edge_id { get; set; }
        public int axis_face_id { get; set; }
        public int count { get; set; }
        public double spacing_deg { get; set; }
        public bool reverse { get; set; }
        public bool equal_spacing { get; set; } = true;
    }

    internal sealed class StandardHolesRequest
    {
        public int face_id { get; set; }
        public List<HoleCenter> holes { get; set; }
        public string standard { get; set; }
        public string fastener { get; set; }
        public string size { get; set; }
        public string hole_type { get; set; }
        public bool through_all { get; set; } = true;
        public double depth_mm { get; set; }
        public double hole_diameter_mm { get; set; }
        public double counterbore_diameter_mm { get; set; }
        public double counterbore_depth_mm { get; set; }
        public double head_clearance_mm { get; set; }
    }

    internal sealed class SaveDocumentRequest
    {
        public string path { get; set; }
    }

    internal sealed class InsertComponentRequest
    {
        public string path { get; set; }
        public string configuration { get; set; }
        public double x_mm { get; set; }
        public double y_mm { get; set; }
        public double z_mm { get; set; }
    }

    internal sealed class AssemblyMateRequest
    {
        public int face_id1 { get; set; }
        public int face_id2 { get; set; }
        public string mate_type { get; set; }
        public string align { get; set; }
        public bool flip { get; set; }
        public double distance_mm { get; set; }
        public double angle_deg { get; set; }
    }

    internal sealed class ExplodeAssemblyRequest
    {
        public string mode { get; set; } = "auto";
        public List<string> component_names { get; set; }
        public double distance_mm { get; set; } = 20.0;
        public string direction { get; set; } = "z";
        public bool reverse { get; set; }
        public double rotation_deg { get; set; }
        public bool rotate_about_origin { get; set; }
        public bool auto_space { get; set; }
    }

    internal sealed class InterferenceCheckRequest
    {
        public bool treat_coincidence_as_interference { get; set; }
        public bool include_multibody { get; set; } = true;
        public bool ignore_hidden_bodies { get; set; } = true;
    }

    internal sealed class CreateSubassemblyRequest
    {
        public string path { get; set; }
        public List<string> component_names { get; set; }
    }

    internal sealed class SetLightweightRequest
    {
        public List<string> component_names { get; set; }
        public string mode { get; set; } = "lightweight";
    }

    internal sealed class CreateSketchOnFaceRequest
    {
        public int face_id { get; set; }
    }

    internal sealed class CreateSketchOnPlaneRequest
    {
        public int plane_index { get; set; }
    }

    internal sealed class SketchLineRequest
    {
        public double start_x_mm { get; set; }
        public double start_y_mm { get; set; }
        public double start_z_mm { get; set; }
        public double end_x_mm { get; set; }
        public double end_y_mm { get; set; }
        public double end_z_mm { get; set; }
    }

    internal sealed class SketchCircleRequest
    {
        public double center_x_mm { get; set; }
        public double center_y_mm { get; set; }
        public double center_z_mm { get; set; }
        public double radius_mm { get; set; }
    }

    internal sealed class SketchRectangleRequest
    {
        public double center_x_mm { get; set; }
        public double center_y_mm { get; set; }
        public double center_z_mm { get; set; }
        public double length_mm { get; set; }
        public double width_mm { get; set; }
    }

    internal sealed class ExtrudeSketchRequest
    {
        public string sketch_name { get; set; }
        public double depth_mm { get; set; }
        public bool is_cut { get; set; }
        public bool through_all { get; set; }
        public bool reverse { get; set; }
        public double draft_angle_deg { get; set; }
        public bool merge { get; set; } = true;
    }

    internal sealed class RevolveSketchRequest
    {
        public string sketch_name { get; set; }
        public int axis_edge_id { get; set; }
        public double angle_deg { get; set; } = 360.0;
        public bool is_cut { get; set; }
        public bool reverse { get; set; }
        public bool merge { get; set; } = true;
    }

    internal sealed class MirrorFeaturesRequest
    {
        public List<string> feature_names { get; set; }
        public int plane_index { get; set; }
        public bool merge { get; set; } = true;
        public bool geometry_pattern { get; set; }
    }

    internal sealed class ShellFacesRequest
    {
        public List<int> face_ids { get; set; }
        public double thickness_mm { get; set; }
        public bool outward { get; set; }
    }

    internal sealed class CaptureViewportRequest
    {
        public string view { get; set; }
    }

    internal sealed class UndoRequest
    {
        public int steps { get; set; }
    }

    internal sealed class FaceInfo
    {
        public int face_id { get; set; }
        public int body_id { get; set; }
        public bool is_planar { get; set; }
        public double area_mm2 { get; set; }
        public double[] normal { get; set; }
        public double[] center_mm { get; set; }
        public double[] box_min_mm { get; set; }
        public double[] box_max_mm { get; set; }
        public string center_source { get; set; }
    }

    internal sealed class EdgeInfo
    {
        public int edge_id { get; set; }
        public int body_id { get; set; }
        public string curve_type { get; set; }
        public bool is_line { get; set; }
        public bool is_closed { get; set; }
        public double length_mm { get; set; }
        public double[] start_mm { get; set; }
        public double[] end_mm { get; set; }
        public double[] midpoint_mm { get; set; }
        public double[] direction { get; set; }
        public int adjacent_face_count { get; set; }
        public string center_source { get; set; }
    }

    internal sealed class ApiResult
    {
        public Dictionary<string, object> Values { get; } = new Dictionary<string, object>();
    }
}
