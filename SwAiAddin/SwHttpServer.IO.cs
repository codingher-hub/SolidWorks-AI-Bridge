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
        private static void WriteResponseSafe(
            HttpListenerContext context,
            int statusCode,
            ApiResponse response)
        {
            try
            {
                WriteResponse(context, statusCode, response);
            }
            catch (Exception ex)
            {
                AddinLog.Error("Failed to write HTTP response.", ex);
            }
        }

        private static void LogRequest(HttpListenerContext context, int statusCode, long elapsedMs)
        {
            AddinLog.Write(string.Format(
                "{0} {1} status={2} elapsed_ms={3}",
                context.Request.HttpMethod,
                context.Request.Url.AbsolutePath,
                statusCode,
                elapsedMs));
        }

        private static string ReadBody(HttpListenerRequest request)
        {
            var declaredLength = request.ContentLength64;
            if (declaredLength == 0)
            {
                return string.Empty;
            }
            if (declaredLength > MaxRequestBodyBytes)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "请求内容过大。",
                    "ContentLength64=" + request.ContentLength64,
                    400);
            }

            using (var reader = new StreamReader(request.InputStream, new UTF8Encoding(false, true), true))
            {
                var body = reader.ReadToEnd();
                if (Encoding.UTF8.GetByteCount(body) > MaxRequestBodyBytes)
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "请求内容过大。",
                        "Decoded request body exceeded the limit.",
                        400);
                }

                return body;
            }
        }

        private static void WriteResponse(HttpListenerContext context, int statusCode, ApiResponse response)
        {
            var payload = Json.Serialize(response);
            var buffer = Encoding.UTF8.GetBytes(payload);
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.ContentEncoding = Encoding.UTF8;
            context.Response.ContentLength64 = buffer.Length;
            context.Response.OutputStream.Write(buffer, 0, buffer.Length);
        }
    }
}
