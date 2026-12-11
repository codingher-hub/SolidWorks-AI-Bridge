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
        public object CheckInterference(InterferenceCheckRequest request)
        {
            var doc = RequireAssemblyDocument();
            var assembly = (IAssemblyDoc)doc;
            IInterferenceDetectionMgr manager = null;
            var interferences = new List<Dictionary<string, object>>();
            var count = 0;
            try
            {
                assembly.ToolsCheckInterference();
                manager = assembly.InterferenceDetectionManager as IInterferenceDetectionMgr;
                if (manager == null)
                {
                    throw new ApiException(
                        ErrorCodes.FeatureCreateFailed,
                        "无法打开干涉检查管理器。",
                        "InterferenceDetectionManager returned null.",
                        500);
                }

                ConfigureInterferenceManager(manager, request);
                count = manager.GetInterferenceCount();
                CollectInterferences(manager.GetInterferences() as object[], interferences);
            }
            finally
            {
                FinishInterferenceManager(manager);
            }

            doc.ClearSelection2(true);
            return new Dictionary<string, object>
            {
                { "interference_count", count },
                { "interferences", interferences },
                { "has_interference", count > 0 }
            };
        }

        private static void ConfigureInterferenceManager(
            IInterferenceDetectionMgr manager,
            InterferenceCheckRequest request)
        {
            manager.TreatCoincidenceAsInterference =
                request.treat_coincidence_as_interference;
            manager.TreatSubAssembliesAsComponents = false;
            manager.IncludeMultibodyPartInterferences = request.include_multibody;
            manager.MakeInterferingPartsTransparent = true;
            manager.CreateFastenersFolder = false;
            manager.IgnoreHiddenBodies = request.ignore_hidden_bodies;
            manager.ShowIgnoredInterferences = false;
            manager.UseTransform = false;
            manager.NonInterferingComponentDisplay =
                (int)swNonInterferingComponentDisplay_e.swNonInterferingComponentDisplay_Wireframe;
        }

        private static void CollectInterferences(
            object[] results,
            List<Dictionary<string, object>> interferences)
        {
            if (results == null)
            {
                return;
            }

            foreach (var result in results)
            {
                var interference = result as IInterference;
                if (interference == null)
                {
                    continue;
                }

                interferences.Add(new Dictionary<string, object>
                {
                    { "volume_mm3", Round(interference.Volume * 1000000000.0) },
                    { "possible_interference", interference.IsPossibleInterference },
                    { "component_names", GetInterferenceComponentNames(interference) }
                });
            }
        }

        private static List<string> GetInterferenceComponentNames(IInterference interference)
        {
            var names = new List<string>();
            var components = interference.Components as object[];
            if (components == null)
            {
                return names;
            }

            foreach (var componentObject in components)
            {
                var component = componentObject as IComponent2;
                if (component != null)
                {
                    names.Add(component.Name2);
                }
            }

            return names;
        }

        private static void FinishInterferenceManager(IInterferenceDetectionMgr manager)
        {
            if (manager == null)
            {
                return;
            }

            try
            {
                manager.Done();
            }
            catch (Exception ex)
            {
                AddinLog.Error("Failed to close the interference detection manager.", ex);
            }
        }
    }
}
