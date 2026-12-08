"""Reapply the GPU thread-group cap inside com.unity.ai.inference.

Package cache edits disappear when Unity resolves the package again. The editor
script runs this only when the marker is missing. Safe to run more than once.
"""

import re
import sys
from pathlib import Path

UNIFORM = """int _SentisGroupOffsetX;
int _SentisGroupOffsetY;
int _SentisGroupOffsetZ;
"""


def skip_ws_comments(text, k):
    n = len(text)
    while k < n:
        if text[k] in " \t\r\n":
            k += 1
            continue
        if text.startswith("//", k):
            nl = text.find("\n", k)
            k = n if nl < 0 else nl + 1
            continue
        if text.startswith("/*", k):
            end = text.find("*/", k + 2)
            k = n if end < 0 else end + 2
            continue
        break
    return k


def patch_shader(text):
    if "_SentisGroupOffsetX" in text:
        return text, 0
    injections = []
    i = 0
    while True:
        j = text.find("[numthreads(", i)
        if j < 0:
            break
        paren = text.find("(", j)
        close = text.find(")", paren)
        if close < 0:
            raise SystemExit("A compute shader has a broken numthreads declaration.")
        dims = [d.strip() for d in text[paren + 1:close].split(",")]
        while len(dims) < 3:
            dims.append("1")
        k = close + 1
        if k < len(text) and text[k] == "]":
            k += 1
        k = skip_ws_comments(text, k)
        if not text.startswith("void", k):
            raise SystemExit("A numthreads declaration is not followed by a kernel.")
        depth = 0
        param_start = None
        param_end = None
        body = None
        p = k + 4
        while p < len(text):
            if text.startswith("//", p):
                nl = text.find("\n", p)
                p = len(text) if nl < 0 else nl + 1
                continue
            if text.startswith("/*", p):
                end = text.find("*/", p + 2)
                p = len(text) if end < 0 else end + 2
                continue
            c = text[p]
            if c == "(":
                if depth == 0:
                    param_start = p
                depth += 1
            elif c == ")":
                depth -= 1
                if depth == 0:
                    param_end = p
            elif c == "{" and depth == 0:
                body = p
                break
            elif c == ";" and depth == 0:
                break
            p += 1
        if body is None or param_start is None or param_end is None:
            raise SystemExit("A compute kernel has no parameter list.")
        params = text[param_start + 1:param_end]
        kinds = re.findall(r"(\w+)\s+(\w+)\s*:\s*SV_(DispatchThreadID|GroupID)\b", params)
        bad = [t for t, name, sem in kinds if t != "uint3"]
        if bad:
            raise SystemExit("A compute kernel uses an unexpected thread-id type: " + ",".join(bad))
        if not kinds:
            raise SystemExit("A compute kernel has no dispatch or group id.")
        lines = []
        for typ, name, sem in kinds:
            if sem == "DispatchThreadID":
                lines.append(f"    {name}.x += (uint)_SentisGroupOffsetX * (uint)({dims[0]});")
                lines.append(f"    {name}.y += (uint)_SentisGroupOffsetY * (uint)({dims[1]});")
                lines.append(f"    {name}.z += (uint)_SentisGroupOffsetZ * (uint)({dims[2]});")
            else:
                lines.append(f"    {name}.x += (uint)_SentisGroupOffsetX;")
                lines.append(f"    {name}.y += (uint)_SentisGroupOffsetY;")
                lines.append(f"    {name}.z += (uint)_SentisGroupOffsetZ;")
        injections.append((body + 1, "\n" + "\n".join(lines) + "\n"))
        i = body + 1
    if not injections:
        return text, 0
    for pos, snippet in reversed(injections):
        text = text[:pos] + snippet + text[pos:]
    return UNIFORM + "\n" + text, len(injections)


def replace_once(path, old, new, label):
    text = path.read_text()
    if "GrokImagineDispatchLimit" in text and old not in text:
        return False
    if old not in text:
        raise SystemExit(label + " no longer matches. The Inference Engine package changed.")
    path.write_text(text.replace(old, new, 1))
    return True


def main():
    root = Path(sys.argv[1])
    shader_root = root / "Runtime/Core/Resources/Sentis"
    helper = root / "Runtime/Core/Backends/GPUCompute/CommandBufferHelper.cs"
    compute_helper = root / "Runtime/Core/Backends/GPUCompute/ComputeHelper.cs"
    gpu = root / "Runtime/Core/Backends/GPUCompute/GPUCompute.cs"
    kernels = 0
    for path in sorted(shader_root.rglob("*.compute")):
        updated, count = patch_shader(path.read_text())
        if count:
            path.write_text(updated)
            kernels += count

    dispatch_old = """        public static void Dispatch(this CommandBuffer cb, ComputeFunction fn, int workItemsX, int workItemsY, int workItemsZ)
        {
            cb.BeginSample(fn.profilerMarker);

            var x = ComputeHelper.IDivC(workItemsX, (int)fn.threadGroupSizeX);
            var y = ComputeHelper.IDivC(workItemsY, (int)fn.threadGroupSizeY);
            var z = ComputeHelper.IDivC(workItemsZ, (int)fn.threadGroupSizeZ);

            // some GFX APIs / GPU hw/drivers have limitation of 65535 per dimension
            if (x > ComputeHelper.SafeDispatchLimit || y > ComputeHelper.SafeDispatchLimit || z > ComputeHelper.SafeDispatchLimit)
                D.LogWarning($"Exceeded safe compute dispatch group count limit per dimension [{x}, {y}, {z}] for {fn.shader.ToString()}");

            cb.DispatchCompute(fn.shader, fn.kernelIndex, x, y, z);

            cb.EndSample(fn.profilerMarker);
        }
"""
    dispatch_new = """        public static void Dispatch(this CommandBuffer cb, ComputeFunction fn, int workItemsX, int workItemsY, int workItemsZ)
        {
            cb.BeginSample(fn.profilerMarker);

            var x = ComputeHelper.IDivC(workItemsX, (int)fn.threadGroupSizeX);
            var y = ComputeHelper.IDivC(workItemsY, (int)fn.threadGroupSizeY);
            var z = ComputeHelper.IDivC(workItemsZ, (int)fn.threadGroupSizeZ);

            // GrokImagineDispatchLimit
            cb.DispatchWithinLimit(fn.shader, fn.kernelIndex, x, y, z);

            cb.EndSample(fn.profilerMarker);
        }
"""
    fast_old = """            // some GFX APIs / GPU hw/drivers have limitation of 65535 per dimension
            if (threadGroupX > ComputeHelper.SafeDispatchLimit || threadGroupY > ComputeHelper.SafeDispatchLimit || threadGroupZ > ComputeHelper.SafeDispatchLimit)
                D.LogWarning($"Exceeded safe compute dispatch group count limit per dimension [{threadGroupX}, {threadGroupY}, {threadGroupZ}] for {fn.shader.ToString()}");

            cb.DispatchCompute(fn.shader, fn.kernelIndex, threadGroupX, threadGroupY, threadGroupZ);
"""
    fast_new = """            // GrokImagineDispatchLimit
            cb.DispatchWithinLimit(fn.shader, fn.kernelIndex, threadGroupX, threadGroupY, threadGroupZ);
"""
    methods = """
        // GrokImagineDispatchLimit: keep every DispatchCompute at or below 65535 groups.
        // Shaders add _SentisGroupOffset* to SV_GroupID and scale SV_DispatchThreadID.
        static readonly int k_SentisGroupOffsetX = Shader.PropertyToID("_SentisGroupOffsetX");
        static readonly int k_SentisGroupOffsetY = Shader.PropertyToID("_SentisGroupOffsetY");
        static readonly int k_SentisGroupOffsetZ = Shader.PropertyToID("_SentisGroupOffsetZ");

        public static void DispatchWithinLimit(this CommandBuffer cb, ComputeShader shader, int kernel, int groupsX, int groupsY, int groupsZ)
        {
            DispatchLimited(groupsX, groupsY, groupsZ, (ox, oy, oz, cx, cy, cz) =>
            {
                cb.SetComputeIntParam(shader, k_SentisGroupOffsetX, ox);
                cb.SetComputeIntParam(shader, k_SentisGroupOffsetY, oy);
                cb.SetComputeIntParam(shader, k_SentisGroupOffsetZ, oz);
                cb.DispatchCompute(shader, kernel, cx, cy, cz);
            });
        }

        public static void DispatchWithinLimit(ComputeShader shader, int kernel, int groupsX, int groupsY, int groupsZ)
        {
            DispatchLimited(groupsX, groupsY, groupsZ, (ox, oy, oz, cx, cy, cz) =>
            {
                shader.SetInt(k_SentisGroupOffsetX, ox);
                shader.SetInt(k_SentisGroupOffsetY, oy);
                shader.SetInt(k_SentisGroupOffsetZ, oz);
                shader.Dispatch(kernel, cx, cy, cz);
            });
        }

        static void DispatchLimited(int groupsX, int groupsY, int groupsZ, Action<int, int, int, int, int, int> dispatch)
        {
            const int limit = 65535;
            bool oversized = groupsX > limit || groupsY > limit || groupsZ > limit;
            bool empty = groupsX <= 0 || groupsY <= 0 || groupsZ <= 0;
            if (!oversized || empty)
            {
                dispatch(0, 0, 0, groupsX, groupsY, groupsZ);
                return;
            }

            for (int gz = 0; gz < groupsZ; gz += limit)
            {
                int countZ = Math.Min(limit, groupsZ - gz);
                for (int gy = 0; gy < groupsY; gy += limit)
                {
                    int countY = Math.Min(limit, groupsY - gy);
                    for (int gx = 0; gx < groupsX; gx += limit)
                    {
                        int countX = Math.Min(limit, groupsX - gx);
                        dispatch(gx, gy, gz, countX, countY, countZ);
                    }
                }
            }
        }

"""
    helper_text = helper.read_text()
    if "DispatchWithinLimit" not in helper_text:
        if dispatch_old not in helper_text or fast_old not in helper_text:
            raise SystemExit("CommandBufferHelper.Dispatch no longer matches.")
        helper_text = helper_text.replace(dispatch_old, dispatch_new, 1).replace(fast_old, fast_new, 1)
        needle = "        public static void SetTensorAsBuffer"
        if needle not in helper_text:
            raise SystemExit("CommandBufferHelper has no insert point.")
        helper.write_text(helper_text.replace(needle, methods + needle, 1))

    ch_old = """            // some GFX APIs / GPU hw/drivers have limitation of 65535 per dimension
            if (x > ComputeHelper.SafeDispatchLimit || y > ComputeHelper.SafeDispatchLimit || z > ComputeHelper.SafeDispatchLimit)
                D.LogWarning($"Exceeded safe compute dispatch group count limit per dimension [{x}, {y}, {z}] for {fn.shader.ToString()}");

            fn.shader.Dispatch(fn.kernelIndex, x, y, z);
"""
    ch_new = """            // GrokImagineDispatchLimit
            CommandBufferHelper.DispatchWithinLimit(fn.shader, fn.kernelIndex, x, y, z);
"""
    replace_once(compute_helper, ch_old, ch_new, "ComputeHelper.Dispatch")

    dft_old = "            cb.DispatchCompute(genfn.shader, genfn.kernelIndex, numTGRequired, 1, 1);"
    dft_new = "            // GrokImagineDispatchLimit\n            cb.DispatchWithinLimit(genfn.shader, genfn.kernelIndex, numTGRequired, 1, 1);"
    replace_once(gpu, dft_old, dft_new, "GPUCompute DFT dispatch")
    print(f"patched kernels {kernels}")


if __name__ == "__main__":
    main()
