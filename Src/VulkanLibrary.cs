using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace VulkanCore
{
    /// <summary>
    /// Static vulkan library loaded from host platform.
    /// </summary>
    public static class VulkanLibrary
    {
        private static readonly IntPtr _handle;

        // Checked while running, so that one build works on every platform. macOS also counts as Unix.
        private static readonly bool _isUnix = Environment.OSVersion.Platform == PlatformID.Unix || Environment.OSVersion.Platform == PlatformID.MacOSX;

        // Note that the loaded Vulkan module is never freed by this assembly because we have no way
        // to guarantee that it's freed after the client application has finished using this
        // assembly. This becomes a problem, for example, when the client application wants to
        // dispose any types of this assembly in a finalizer. In that case, we don't know in which
        // order the finalizers are run.

        // If for some reason, the client application wishes to unload Vulkan module when the process
        // is still running, it may do so resorting to its platforms load and free library methods
        // similar to what is done in this class. In order to successfully unload the module, it will
        // need to get a handle to the module using LoadLibrary/dlopen. Note that this will increase
        // the CLR ref count to 2 which means that the handle must be freed TWICE using FreeLibrary/dlclose.

        static VulkanLibrary()
        {
            foreach (string libraryName in GetVulkanLibraryNameCandidates())
            {
                IntPtr handle = LoadLibrary(libraryName);

                if (handle != IntPtr.Zero)
                {
                    _handle = handle;
                    break;
                }
            }

            if (_handle == IntPtr.Zero)
                throw new NotImplementedException(
                    "Vulkan native library was not found.");
        }

        public static TDelegate GetStaticProc<TDelegate>(string procName)
            where TDelegate : class
        {
            IntPtr handle = GetStaticProcAddress(procName);

            return handle == IntPtr.Zero
                ? null
                : Interop.GetDelegateForFunctionPointer<TDelegate>(handle);
        }

        public static IntPtr GetStaticProcAddress(string procName)
            => _isUnix ? UnixGetProcAddress(_handle, procName) : Kernel32GetProcAddress(_handle, procName);

        private static IntPtr LoadLibrary(string fileName)
            => _isUnix ? UnixLoadLibrary(fileName) : Kernel32LoadLibrary(fileName);

        private static IEnumerable<string> GetVulkanLibraryNameCandidates()
        {
            string configured = AppDomain.CurrentDomain.GetData("DigitalClient.VulkanLibraryPath") as string;
            if (!string.IsNullOrEmpty(configured))
            {
                yield return configured;
                yield break;
            }

            if (_isUnix)
            {
                string location = typeof(VulkanLibrary).Assembly.Location;
                string directory = string.IsNullOrEmpty(location) ? null : Path.GetDirectoryName(location);
                if (string.IsNullOrEmpty(directory))
                    directory = AppDomain.CurrentDomain.BaseDirectory;

                // A signed macOS app keeps its native libraries in Contents/Frameworks.
                string bundled = Path.GetFullPath(Path.Combine(Path.Combine(directory, ".."), "Frameworks/libMoltenVK.dylib"));
                if (File.Exists(bundled))
                    yield return bundled;

                string local = Path.Combine(directory, "libMoltenVK.dylib");
                if (File.Exists(local))
                    yield return local;

                yield return "libvulkan.so.1"; // Known to be present on Ubuntu 16.
                yield return "libvulkan.so";   // Known to be present on Android 7.
                yield return "libMoltenVK.dylib"; // Using MoltenVK on MacOS.
            }
            else
            {
                yield return "vulkan-1.dll";
            }

        }

        [DllImport("kernel32", EntryPoint = "LoadLibrary")]
        private static extern IntPtr Kernel32LoadLibrary(string fileName);

        [DllImport("kernel32", EntryPoint = "GetProcAddress")]
        private static extern IntPtr Kernel32GetProcAddress(IntPtr module, string procName);

        // "libdl" alone only exists on Linux when development packages are installed.
        private static IntPtr UnixLoadLibrary(string fileName)
        {
            try
            {
                return LinuxLoadLibrary(fileName, RtldNow);
            }
            catch (DllNotFoundException)
            {
                return MacLoadLibrary(fileName, RtldNow);
            }
        }

        private static IntPtr UnixGetProcAddress(IntPtr handle, string name)
        {
            try
            {
                return LinuxGetProcAddress(handle, name);
            }
            catch (DllNotFoundException)
            {
                return MacGetProcAddress(handle, name);
            }
        }

        [DllImport("libdl.so.2", EntryPoint = "dlopen")]
        private static extern IntPtr LinuxLoadLibrary(string fileName, int flags);

        [DllImport("libdl.so.2", EntryPoint = "dlsym")]
        private static extern IntPtr LinuxGetProcAddress(IntPtr handle, string name);

        [DllImport("libSystem.dylib", EntryPoint = "dlopen")]
        private static extern IntPtr MacLoadLibrary(string fileName, int flags);

        [DllImport("libSystem.dylib", EntryPoint = "dlsym")]
        private static extern IntPtr MacGetProcAddress(IntPtr handle, string name);

        private const int RtldNow = 2;
    }
}
