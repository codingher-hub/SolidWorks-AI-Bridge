using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SwAiAddin
{
    internal sealed partial class SwHttpServer
    {
        private object RouteDocument(string path, string body)
        {
            switch (path)
            {
                case "/health":
                    return _controller.GetStatus();
                case "/new_document":
                    return _controller.NewDocument(Json.Deserialize<NewDocumentRequest>(body));
                case "/open_document":
                    return _controller.OpenDocument(Json.Deserialize<OpenDocumentRequest>(body));
                case "/activate_document":
                    return _controller.ActivateDocument(Json.Deserialize<ActivateDocumentRequest>(body));
                case "/close_document":
                    return _controller.CloseDocument(Json.Deserialize<CloseDocumentRequest>(body));
                case "/save_active_document":
                    return _controller.SaveActiveDocument();
                case "/save_document_as":
                    return _controller.SaveDocument(Json.Deserialize<SaveDocumentRequest>(body));
                case "/save_document":
                    return _controller.SaveDocument(Json.Deserialize<SaveDocumentRequest>(body));
                case "/list_documents":
                    return _controller.ListDocuments();
                default:
                    return null;
            }
        }

        private object RoutePart(string path, string body)
        {
            switch (path)
            {
                case "/new_part":
                    return _controller.NewPart();
                case "/create_box":
                    return _controller.CreateBox(Json.Deserialize<CreateBoxRequest>(body));
                case "/create_spur_gear":
                    return _controller.CreateSpurGear(Json.Deserialize<CreateSpurGearRequest>(body));
                case "/create_plate":
                    return _controller.CreatePlate(Json.Deserialize<CreatePlateRequest>(body));
                case "/create_mounting_plate":
                    return _controller.CreateMountingPlate(Json.Deserialize<CreateMountingPlateRequest>(body));
                case "/cut_circles_on_face":
                    return _controller.CutCirclesOnFace(Json.Deserialize<CutCirclesRequest>(body));
                case "/inspect_faces":
                    return _controller.InspectFaces();
                case "/inspect_edges":
                    return _controller.InspectEdges();
                case "/fillet_edges":
                    return _controller.FilletEdges(Json.Deserialize<FilletEdgesRequest>(body));
                case "/chamfer_edges":
                    return _controller.ChamferEdges(Json.Deserialize<ChamferEdgesRequest>(body));
                case "/inspect_model":
                    return _controller.InspectModel(Json.Deserialize<InspectModelRequest>(body));
                case "/extrude_circle_on_face":
                    return _controller.ExtrudeCircleOnFace(Json.Deserialize<ExtrudeCircleRequest>(body));
                case "/extrude_rectangle_on_face":
                    return _controller.ExtrudeRectangleOnFace(Json.Deserialize<ExtrudeRectangleRequest>(body));
                case "/cut_counterbore_holes_on_face":
                    return _controller.CutCounterboreHolesOnFace(Json.Deserialize<CounterboreHolesRequest>(body));
                case "/linear_pattern":
                    return _controller.LinearPattern(Json.Deserialize<LinearPatternRequest>(body));
                case "/circular_pattern":
                    return _controller.CircularPattern(Json.Deserialize<CircularPatternRequest>(body));
                case "/create_standard_holes_on_face":
                    return _controller.CreateStandardHolesOnFace(Json.Deserialize<StandardHolesRequest>(body));
                default:
                    return null;
            }
        }

        private object RouteAssembly(string path, string body)
        {
            switch (path)
            {
                case "/new_assembly":
                    return _controller.NewAssembly();
                case "/insert_component":
                    return _controller.InsertComponent(Json.Deserialize<InsertComponentRequest>(body));
                case "/inspect_assembly":
                    return _controller.InspectAssembly();
                case "/inspect_assembly_faces":
                    return _controller.InspectAssemblyFaces();
                case "/add_assembly_mate":
                    return _controller.AddAssemblyMate(Json.Deserialize<AssemblyMateRequest>(body));
                case "/explode_assembly":
                    return _controller.ExplodeAssembly(Json.Deserialize<ExplodeAssemblyRequest>(body));
                case "/collapse_exploded":
                    return _controller.CollapseExploded();
                case "/check_interference":
                    return _controller.CheckInterference(Json.Deserialize<InterferenceCheckRequest>(body));
                case "/create_subassembly":
                    return _controller.CreateSubassembly(Json.Deserialize<CreateSubassemblyRequest>(body));
                case "/set_assembly_lightweight":
                    return _controller.SetAssemblyLightweight(Json.Deserialize<SetLightweightRequest>(body));
                default:
                    return null;
            }
        }

        private object RouteSketch(string path, string body)
        {
            switch (path)
            {
                case "/create_sketch_on_face":
                    return _controller.CreateSketchOnFace(Json.Deserialize<CreateSketchOnFaceRequest>(body));
                case "/create_sketch_on_plane":
                    return _controller.CreateSketchOnPlane(Json.Deserialize<CreateSketchOnPlaneRequest>(body));
                case "/sketch_line":
                    return _controller.SketchLine(Json.Deserialize<SketchLineRequest>(body), false);
                case "/sketch_centerline":
                    return _controller.SketchLine(Json.Deserialize<SketchLineRequest>(body), true);
                case "/sketch_circle":
                    return _controller.SketchCircle(Json.Deserialize<SketchCircleRequest>(body));
                case "/sketch_rectangle":
                    return _controller.SketchRectangle(Json.Deserialize<SketchRectangleRequest>(body));
                case "/close_sketch":
                    return _controller.CloseSketch();
                default:
                    return null;
            }
        }

        private object RouteFeature(string path, string body)
        {
            switch (path)
            {
                case "/extrude_sketch":
                    return _controller.ExtrudeSketch(Json.Deserialize<ExtrudeSketchRequest>(body));
                case "/revolve_sketch":
                    return _controller.RevolveSketch(Json.Deserialize<RevolveSketchRequest>(body));
                case "/mirror_features":
                    return _controller.MirrorFeatures(Json.Deserialize<MirrorFeaturesRequest>(body));
                case "/shell_faces":
                    return _controller.ShellFaces(Json.Deserialize<ShellFacesRequest>(body));
                default:
                    return null;
            }
        }

        private object RouteView(string path, string body)
        {
            switch (path)
            {
                case "/capture_viewport":
                    return _controller.CaptureViewport(Json.Deserialize<CaptureViewportRequest>(body));
                case "/undo":
                    return _controller.Undo(Json.Deserialize<UndoRequest>(body));
                default:
                    return null;
            }
        }

        private object RouteDrawing(string path, string body)
        {
            switch (path)
            {
                case "/create_drawing_views":
                    return _controller.CreateDrawingViews(Json.Deserialize<CreateDrawingViewsRequest>(body));
                case "/inspect_drawing":
                    return _controller.InspectDrawing(Json.Deserialize<InspectDrawingRequest>(body));
                case "/insert_drawing_dimensions":
                    return _controller.InsertDrawingDimensions(Json.Deserialize<InsertDrawingDimensionsRequest>(body));
                case "/insert_drawing_annotation":
                    return _controller.InsertDrawingAnnotation(Json.Deserialize<InsertDrawingAnnotationRequest>(body));
                case "/add_bom":
                    return _controller.InsertBom(Json.Deserialize<InsertBomRequest>(body));
                case "/add_bom_balloons":
                    return _controller.InsertDrawingBomBalloons(Json.Deserialize<InsertBomBalloonsRequest>(body));
                case "/export_manufacturing":
                    return _controller.ExportManufacturing(Json.Deserialize<ExportManufacturingRequest>(body));
                case "/export_drawing_dxf":
                    return _controller.ExportDrawingDxf(Json.Deserialize<ExportDrawingDxfRequest>(body));
                default:
                    return null;
            }
        }

        private object RouteEngineeringCommands(string path, string body)
        {
            switch (path)
            {
                case "/inspect_coordinate_systems":
                    return _controller.InspectCoordinateSystems(Json.Deserialize<InspectCoordinateSystemsRequest>(body));
                case "/create_reference_plane":
                    return _controller.CreateReferencePlane(Json.Deserialize<CreateReferencePlaneRequest>(body));
                case "/create_reference_axis":
                    return _controller.CreateReferenceAxis(Json.Deserialize<CreateReferenceAxisRequest>(body));
                case "/create_reference_point":
                    return _controller.CreateReferencePoint(Json.Deserialize<CreateReferencePointRequest>(body));
                case "/create_coordinate_system":
                    return _controller.CreateCoordinateSystem(Json.Deserialize<CreateCoordinateSystemRequest>(body));
                case "/transform_coordinates":
                    return _controller.TransformCoordinates(Json.Deserialize<InspectCoordinatesRequest>(body));
                case "/inspect_material":
                    return _controller.InspectMaterial(Json.Deserialize<MaterialInspectionRequest>(body));
                case "/set_material":
                    return _controller.SetMaterial(Json.Deserialize<MaterialRequest>(body));
                case "/inspect_geometry_properties":
                    return _controller.InspectGeometryProperties(Json.Deserialize<GeometryPropertiesRequest>(body));
                case "/inspect_feature":
                    return _controller.InspectFeature(Json.Deserialize<FeatureMutationRequest>(body));
                case "/rename_feature":
                    return _controller.RenameFeature(Json.Deserialize<RenameFeatureRequest>(body));
                case "/delete_feature":
                    return _controller.DeleteFeature(Json.Deserialize<FeatureMutationRequest>(body));
                case "/set_feature_state":
                    return _controller.SetFeatureState(Json.Deserialize<FeatureStateRequest>(body));
                case "/inspect_assembly_mates":
                    return _controller.InspectAssemblyMates();
                case "/edit_assembly_mate":
                    return _controller.EditAssemblyMate(Json.Deserialize<EditAssemblyMateRequest>(body));
                case "/rename_dimension":
                    return _controller.RenameDimension(Json.Deserialize<RenameDimensionRequest>(body));
                case "/inspect_configurations":
                    return _controller.InspectConfigurations(Json.Deserialize<EngineeringConfigurationListRequest>(body));
                case "/create_configuration":
                    return _controller.CreateConfiguration(Json.Deserialize<EngineeringConfigurationRequest>(body));
                case "/set_active_configuration":
                    return _controller.SetActiveConfiguration(Json.Deserialize<EngineeringConfigurationRequest>(body));
                case "/delete_configuration":
                    return _controller.DeleteConfiguration(Json.Deserialize<EngineeringConfigurationRequest>(body));
                default:
                    return null;
            }
        }

        private object RouteValidationCommands(string path, string body)
        {
            switch (path)
            {
                case "/inspect_assembly_constraints":
                    return _controller.InspectAssemblyConstraints(Json.Deserialize<InspectAssemblyConstraintsRequest>(body));
                case "/inspect_dimensions":
                    return _controller.InspectDimensions(Json.Deserialize<InspectDimensionsRequest>(body));
                case "/set_dimension":
                    return _controller.SetDimension(Json.Deserialize<SetDimensionRequest>(body));
                case "/set_component_pose":
                    return _controller.SetComponentPose(Json.Deserialize<SetComponentPoseRequest>(body));
                case "/check_model_rules":
                    return _controller.CheckModelRules(Json.Deserialize<CheckModelRulesRequest>(body));
                default:
                    return null;
            }
        }

        private object RouteSimulationCommands(string path, string body)
        {
            switch (path)
            {
                case "/create_simulation_study":
                    return _controller.CreateSimulationStudy(Json.Deserialize<CreateSimulationStudyRequest>(body));
                case "/assign_simulation_material":
                    return _controller.AssignSimulationMaterial(Json.Deserialize<AssignSimulationMaterialRequest>(body));
                case "/add_simulation_restraint":
                    return _controller.AddSimulationRestraint(Json.Deserialize<AddSimulationRestraintRequest>(body));
                case "/add_simulation_force":
                    return _controller.AddSimulationForce(Json.Deserialize<AddSimulationForceRequest>(body));
                case "/add_simulation_global_force":
                    return _controller.AddSimulationGlobalForce(Json.Deserialize<AddSimulationGlobalForceRequest>(body));
                case "/add_simulation_pressure":
                    return _controller.AddSimulationPressure(Json.Deserialize<AddSimulationPressureRequest>(body));
                case "/create_simulation_mesh":
                    return _controller.CreateSimulationMesh(Json.Deserialize<CreateSimulationMeshRequest>(body));
                case "/run_simulation_study":
                    return _controller.RunSimulationStudy(Json.Deserialize<RunSimulationStudyRequest>(body));
                case "/get_simulation_results":
                    return _controller.GetSimulationResults(Json.Deserialize<GetSimulationResultsRequest>(body));
                default:
                    return null;
            }
        }
    }
}
