using System;
using System.Runtime.InteropServices;
using VulkanCore.Khr;

namespace VulkanCore.Ext
{
    public static class MetalSurface
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct CreateInfo
        {
            public int Type;
            public IntPtr Next;
            public uint Flags;
            public IntPtr Layer;
        }

        private delegate Result CreateSurfaceDelegate(IntPtr instance, ref CreateInfo info, IntPtr allocator, out long surface);

        public static SurfaceKhr CreateMetalSurfaceExt(this Instance instance, IntPtr layer)
        {
            if (layer == IntPtr.Zero)
                throw new ArgumentException("A CAMetalLayer is required.", nameof(layer));

            CreateSurfaceDelegate create = instance.GetProc<CreateSurfaceDelegate>("vkCreateMetalSurfaceEXT");
            if (create == null)
                throw new NotSupportedException("VK_EXT_metal_surface is unavailable.");

            CreateInfo info = new CreateInfo { Type = 1000217000, Layer = layer };
            long handle;
            VulkanException.ThrowForInvalidResult(create(instance, ref info, IntPtr.Zero, out handle));
            AllocationCallbacks? allocator = null;
            return new SurfaceKhr(instance, ref allocator, handle);
        }
    }
}
