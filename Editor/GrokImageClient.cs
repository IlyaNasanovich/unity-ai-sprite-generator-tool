using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace GrokImagine
{
    sealed class GrokImageException : Exception
    {
        public GrokImageException(long status, string message)
            : base(message)
        {
            Status = status;
        }

        public long Status { get; }
    }

    static class GrokImageClient
    {
        public const int TimeoutSeconds = 300;

        public static async Task<IReadOnlyList<byte[]>> GenerateAsync(
            string token,
            string prompt,
            int count,
            string aspectRatio,
            CancellationToken cancellation)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new GrokImageException(0, "Add grok_token to internal_keys.json in the Unity project root.");
            }

            cancellation.ThrowIfCancellationRequested();
            var payload = GrokImageRequest.Build(prompt, count, aspectRatio);
            using (var request = new UnityWebRequest(GrokImageRequest.Endpoint, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(payload));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Authorization", "Bearer " + token.Trim());
                request.timeout = TimeoutSeconds;
                await WaitForRequest(request, cancellation);
                if (cancellation.IsCancellationRequested)
                {
                    throw new OperationCanceledException(cancellation);
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    throw new GrokImageException(request.responseCode, DescribeFailure(request));
                }

                var body = request.downloadHandler.text ?? "";
                var encoded = GrokImageResponse.ReadBase64Images(body);
                if (encoded.Count > 0)
                {
                    return DecodeImages(encoded);
                }

                var urls = GrokImageResponse.ReadImageUrls(body);
                if (urls.Count == 0)
                {
                    var message = GrokImageResponse.ReadErrorMessage(body);
                    if (string.IsNullOrEmpty(message))
                    {
                        message = "The API response did not include any images.";
                    }

                    throw new GrokImageException(request.responseCode, Trim(message));
                }

                var downloaded = new List<byte[]>(urls.Count);
                foreach (var url in urls)
                {
                    cancellation.ThrowIfCancellationRequested();
                    downloaded.Add(await DownloadAsync(url, cancellation));
                }

                return downloaded;
            }
        }

        static List<byte[]> DecodeImages(List<string> encoded)
        {
            var images = new List<byte[]>(encoded.Count);
            foreach (var value in encoded)
            {
                var payload = value;
                var marker = "base64,";
                var markerIndex = payload.IndexOf(marker, StringComparison.Ordinal);
                if (payload.StartsWith("data:", StringComparison.Ordinal) && markerIndex >= 0)
                {
                    payload = payload.Substring(markerIndex + marker.Length);
                }

                try
                {
                    images.Add(Convert.FromBase64String(payload));
                }
                catch (FormatException)
                {
                    throw new GrokImageException(0, "The API returned image data that is not valid base64.");
                }
            }

            return images;
        }

        static async Task<byte[]> DownloadAsync(string url, CancellationToken cancellation)
        {
            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = TimeoutSeconds;
                await WaitForRequest(request, cancellation);
                if (request.result != UnityWebRequest.Result.Success)
                {
                    throw new GrokImageException(request.responseCode, "Could not download a generated image.");
                }

                return request.downloadHandler.data;
            }
        }

        static Task WaitForRequest(UnityWebRequest request, CancellationToken cancellation)
        {
            var completion = new TaskCompletionSource<bool>();
            var operation = request.SendWebRequest();
            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                if (cancellation.IsCancellationRequested)
                {
                    EditorApplication.update -= tick;
                    if (!operation.isDone)
                    {
                        request.Abort();
                    }

                    completion.TrySetCanceled();
                    return;
                }

                if (!operation.isDone)
                {
                    return;
                }

                EditorApplication.update -= tick;
                completion.TrySetResult(true);
            };
            EditorApplication.update += tick;
            return completion.Task;
        }

        static string DescribeFailure(UnityWebRequest request)
        {
            var body = request.downloadHandler == null ? "" : request.downloadHandler.text;
            var message = GrokImageResponse.ReadErrorMessage(body);
            if (string.IsNullOrEmpty(message))
            {
                message = request.error;
            }

            if (string.IsNullOrEmpty(message))
            {
                message = "Image generation failed.";
            }

            if (request.responseCode == 401)
            {
                message = "The API rejected the token. Check grok_token in internal_keys.json. " + message;
            }

            return Trim(message);
        }

        static string Trim(string message)
        {
            message = (message ?? "").Trim();
            if (message.Length == 0)
            {
                return "Image generation failed.";
            }

            if (message.Length > 600)
            {
                return message.Substring(0, 600) + "...";
            }

            return message;
        }
    }
}
