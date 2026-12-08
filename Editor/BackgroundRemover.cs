using System;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

namespace GrokImagine
{
    public static class BackgroundRemover
    {
        public const int InferenceSize = 1024;
        public const string ProjectModelPath = "Assets/GrokImagine/Models/model_fp16.onnx";

        static ModelAsset _asset;
        static Model _runtime;
        static Worker _worker;
        static int _outputIndex;

        public static ModelAsset FindProjectModel()
        {
            return AssetDatabase.LoadAssetAtPath<ModelAsset>(ProjectModelPath);
        }

        public static void Release()
        {
            var releaseMemory = _worker != null || _runtime != null;
            if (_worker != null)
            {
                _worker.Dispose();
                _worker = null;
            }

            _asset = null;
            _runtime = null;
            _outputIndex = 0;
            if (releaseMemory)
            {
                GC.Collect();
            }
        }

        public static Texture2D Remove(Texture2D source, ModelAsset model)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (model == null)
            {
                throw new InvalidOperationException("Assign the BiRefNet ModelAsset before removing the background.");
            }

            if (!source.isReadable)
            {
                throw new InvalidOperationException("The image must be readable before the background can be removed.");
            }

            if (source.width <= 0 || source.height <= 0)
            {
                throw new InvalidOperationException("The image has no pixels.");
            }

            EnsureWorker(model);

            var pixels = source.GetPixels32();
            var topDown = BackgroundMask.FlipVertical(pixels, source.width, source.height);
            var normalized = BackgroundMask.BuildNormalizedInput(topDown, source.width, source.height, InferenceSize);
            Tensor<float> input = null;
            Tensor<float> cpu = null;
            try
            {
                input = new Tensor<float>(new TensorShape(1, 3, InferenceSize, InferenceSize), normalized);
                _worker.Schedule(input);
                var peeked = _worker.PeekOutput(_outputIndex) as Tensor<float>;
                if (peeked == null)
                {
                    throw new InvalidOperationException("The background model did not return a float mask.");
                }

                cpu = peeked.ReadbackAndClone();
                var mask = ReadMask(cpu);
                var prepared = BackgroundMask.PrepareMask(mask.values);
                var cutout = BackgroundMask.ApplyAlpha(pixels, source.width, source.height, prepared, mask.width, mask.height);
                var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                texture.hideFlags = HideFlags.HideAndDontSave;
                texture.SetPixels32(cutout);
                texture.Apply(false, false);
                return texture;
            }
            finally
            {
                if (input != null)
                {
                    input.Dispose();
                }

                if (cpu != null)
                {
                    cpu.Dispose();
                }
            }
        }

        static void EnsureWorker(ModelAsset model)
        {
            if (_worker != null && _asset == model)
            {
                return;
            }

            Release();
            var runtime = ModelLoader.Load(model);
            if (runtime == null)
            {
                throw new InvalidOperationException("Unity could not load the background model.");
            }

            if (runtime.inputs == null || runtime.inputs.Count == 0)
            {
                throw new InvalidOperationException("The background model has no inputs.");
            }

            if (runtime.outputs == null || runtime.outputs.Count == 0)
            {
                throw new InvalidOperationException("The background model has no outputs.");
            }

            var input = runtime.inputs[0];
            if (input.dataType != DataType.Float)
            {
                throw new InvalidOperationException("The background model input must be float32.");
            }

            if (!input.shape.isRankDynamic && input.shape.rank == 4)
            {
                var height = input.shape.Get(2);
                var width = input.shape.Get(3);
                if (height > 0 && width > 0)
                {
                    if (height != width || height != InferenceSize)
                    {
                        throw new InvalidOperationException(
                            "This model expects " + width + "x" + height + ". Background removal runs at 1024x1024.");
                    }
                }
            }

            _outputIndex = runtime.outputs.Count - 1;
            _runtime = runtime;
            _worker = new Worker(_runtime, BackendType.GPUCompute);
            _asset = model;
        }

        static MaskPlane ReadMask(Tensor<float> tensor)
        {
            var shape = tensor.shape;
            if (shape.rank < 2)
            {
                throw new InvalidOperationException("The background model returned a mask with rank " + shape.rank + ".");
            }

            var data = tensor.DownloadToArray();
            int width;
            int height;
            float[] values;
            if (shape.rank == 4 && shape[3] <= 4 && shape[1] > 4)
            {
                height = shape[1];
                width = shape[2];
                var channels = shape[3];
                values = new float[width * height];
                for (var i = 0; i < values.Length; i++)
                {
                    values[i] = data[i * channels];
                }
            }
            else
            {
                width = shape[-1];
                height = shape[-2];
                var plane = width * height;
                if (plane <= 0 || data.Length < plane)
                {
                    throw new InvalidOperationException("The background model returned an empty mask.");
                }

                if (data.Length == plane)
                {
                    values = data;
                }
                else
                {
                    values = new float[plane];
                    Array.Copy(data, 0, values, 0, plane);
                }
            }

            return new MaskPlane(values, width, height);
        }

        readonly struct MaskPlane
        {
            public MaskPlane(float[] values, int width, int height)
            {
                this.values = values;
                this.width = width;
                this.height = height;
            }

            public readonly float[] values;
            public readonly int width;
            public readonly int height;
        }
    }
}
