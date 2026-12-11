using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swpublished;

namespace SwAiAddin
{
    [ComVisible(true)]
    [Guid(AddinGuid)]
    [ProgId("SwAiAddin.SwAddin")]
    [ClassInterface(ClassInterfaceType.None)]
    public class SwAddin : ISwAddin
    {
        public const string AddinGuid = "F9833B16-5FEA-4570-957B-2047DE09DF83";

        private ISldWorks _swApp;
        private int _addinCookie;
        private Control _dispatcher;
        private SwController _controller;
        private SwHttpServer _httpServer;

        public bool ConnectToSW(object ThisSW, int Cookie)
        {
            try
            {
                _swApp = (ISldWorks)ThisSW;
                _addinCookie = Cookie;

                _dispatcher = new Control();
                _dispatcher.CreateControl();
                var handle = _dispatcher.Handle;
                if (handle == IntPtr.Zero)
                {
                    throw new InvalidOperationException("Failed to create the SolidWorks dispatcher.");
                }

                _controller = new SwController(_swApp);
                _httpServer = new SwHttpServer(_controller, _dispatcher);
                _httpServer.Start();
                AddinLog.Write("SwAiAddin connected.");
                return true;
            }
            catch (Exception ex)
            {
                AddinLog.Error("SwAiAddin failed to connect.", ex);
                DisposeResources();
                return false;
            }
        }

        public bool DisconnectFromSW()
        {
            DisposeResources();
            AddinLog.Write("SwAiAddin disconnected.");
            return true;
        }

        [ComRegisterFunction]
        public static void RegisterFunction(Type type)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(
                @"Software\SolidWorks\Addins\{" + type.GUID.ToString().ToUpperInvariant() + "}"))
            {
                key.SetValue(null, 1, RegistryValueKind.DWord);
                key.SetValue("Title", "SW AI MCP Bridge");
                key.SetValue("Description", "AI Agent Bridge for SolidWorks");
            }
        }

        [ComUnregisterFunction]
        public static void UnregisterFunction(Type type)
        {
            Registry.CurrentUser.DeleteSubKeyTree(
                @"Software\SolidWorks\Addins\{" + type.GUID.ToString().ToUpperInvariant() + "}",
                false);
        }

        private void DisposeResources()
        {
            if (_httpServer != null)
            {
                _httpServer.Dispose();
                _httpServer = null;
            }

            _controller = null;

            if (_dispatcher != null)
            {
                try
                {
                    if (_dispatcher.IsHandleCreated)
                    {
                        _dispatcher.Invoke(new Action(() => _dispatcher.Dispose()));
                    }
                    else
                    {
                        _dispatcher.Dispose();
                    }
                }
                catch (Exception ex)
                {
                    AddinLog.Error("Failed to dispose dispatcher on the UI thread.", ex);
                    _dispatcher.Dispose();
                }

                _dispatcher = null;
            }

            if (_swApp != null)
            {
                try
                {
                    Marshal.ReleaseComObject(_swApp);
                }
                catch (Exception ex)
                {
                    AddinLog.Error("Failed to release the SolidWorks COM object.", ex);
                }

                _swApp = null;
            }
        }
    }
}
