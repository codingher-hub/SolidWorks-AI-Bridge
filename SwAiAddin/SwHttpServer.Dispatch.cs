using System;
using System.Collections.Generic;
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
        private object ExecuteOnMainThread(Func<object> action, TimeSpan timeout)
        {
            if (!_requestGate.Wait(GateTimeout))
            {
                throw new ApiException(
                    ErrorCodes.SolidWorksBusy,
                    "SolidWorks 正在处理其他操作，请稍后再试。",
                    "Timed out waiting for the request gate.",
                    503);
            }

            try
            {
                EnsureDispatcherReady();
                var completion = Dispatch(action);
                var completed = Task.WhenAny(completion.Task, Task.Delay(timeout))
                    .GetAwaiter()
                    .GetResult();
                if (!ReferenceEquals(completed, completion.Task))
                {
                    throw new ApiException(
                        ErrorCodes.SolidWorksBusy,
                        "SolidWorks 响应超时，请检查当前模型或稍后再试。",
                        "Timed out waiting for the SolidWorks main thread.",
                        503);
                }

                return completion.Task.GetAwaiter().GetResult();
            }
            finally
            {
                _requestGate.Release();
            }
        }

        private void EnsureDispatcherReady()
        {
            if (_dispatcher.IsDisposed || !_dispatcher.IsHandleCreated)
            {
                throw new ApiException(
                    ErrorCodes.SolidWorksBusy,
                    "SolidWorks 插件尚未准备好。",
                    "Dispatcher is unavailable.",
                    503);
            }
        }

        private TaskCompletionSource<object> Dispatch(Func<object> action)
        {
            var completion = new TaskCompletionSource<object>();
            try
            {
                _dispatcher.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        completion.TrySetResult(action());
                    }
                    catch (Exception ex)
                    {
                        completion.TrySetException(ex);
                    }
                }));
            }
            catch (Exception ex)
            {
                throw new ApiException(
                    ErrorCodes.SolidWorksBusy,
                    "无法把请求切换到 SolidWorks 主线程。",
                    ex.ToString(),
                    503);
            }

            return completion;
        }
    }
}
