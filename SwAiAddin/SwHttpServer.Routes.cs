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
    }
}
