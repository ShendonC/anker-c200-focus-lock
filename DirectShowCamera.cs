using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace AnkerC200FocusLock
{
    public sealed class CameraDeviceInfo
    {
        public string FriendlyName { get; set; }
        public string DevicePath { get; set; }

        public override string ToString()
        {
            return FriendlyName;
        }
    }

    public sealed class FocusRange
    {
        public int Min { get; set; }
        public int Max { get; set; }
        public int Step { get; set; }
        public int Default { get; set; }
        public bool SupportsAuto { get; set; }
        public bool SupportsManual { get; set; }
    }

    public sealed class FocusState
    {
        public bool Connected { get; set; }
        public int Value { get; set; }
        public bool IsAuto { get; set; }
        public string Error { get; set; }
    }

    public static class DirectShowCamera
    {
        private static readonly Guid CLSID_SystemDeviceEnum = new Guid("62BE5D10-60EB-11d0-BD3B-00A0C911CE86");
        private static readonly Guid CLSID_VideoInputDeviceCategory = new Guid("860BB310-5D01-11d0-BD3B-00A0C911CE86");
        private static readonly Guid IID_IBaseFilter = new Guid("56a86895-0ad4-11ce-b03a-0020af0ba770");

        private const int CameraControl_Focus = 6;
        private const int CameraControl_Flags_Auto = 1;
        private const int CameraControl_Flags_Manual = 2;

        [ComImport, Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICreateDevEnum
        {
            [PreserveSig]
            int CreateClassEnumerator([In] ref Guid pType, [Out] out IEnumMoniker ppEnumMoniker, [In] int dwFlags);
        }

        [ComImport, Guid("55272A00-42CB-11CE-8135-00AA004BB851"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyBag
        {
            [PreserveSig]
            int Read([In, MarshalAs(UnmanagedType.LPWStr)] string pszPropName, [Out, MarshalAs(UnmanagedType.Struct)] out object pVar, [In] IntPtr pErrorLog);
            [PreserveSig]
            int Write([In, MarshalAs(UnmanagedType.LPWStr)] string pszPropName, [In, MarshalAs(UnmanagedType.Struct)] ref object pVar);
        }

        [ComImport, Guid("C6E13370-30AC-11d0-A18C-00A0C9118956"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAMCameraControl
        {
            [PreserveSig]
            int GetRange(int Property, out int pMin, out int pMax, out int pSteppingDelta, out int pDefault, out int pCapsFlags);
            [PreserveSig]
            int Set(int Property, int lValue, int Flags);
            [PreserveSig]
            int Get(int Property, out int lValue, out int Flags);
        }

        public static List<CameraDeviceInfo> ListDevices()
        {
            var result = new List<CameraDeviceInfo>();
            ICreateDevEnum devEnum = null;
            IEnumMoniker enumMoniker = null;
            try
            {
                Type enumType = Type.GetTypeFromCLSID(CLSID_SystemDeviceEnum);
                devEnum = (ICreateDevEnum)Activator.CreateInstance(enumType);
                Guid cat = CLSID_VideoInputDeviceCategory;
                int hr = devEnum.CreateClassEnumerator(ref cat, out enumMoniker, 0);
                if (hr != 0 || enumMoniker == null)
                    return result;

                IMoniker[] monikers = new IMoniker[1];
                while (enumMoniker.Next(1, monikers, IntPtr.Zero) == 0)
                {
                    IMoniker moniker = monikers[0];
                    IPropertyBag bag = null;
                    try
                    {
                        Guid bagGuid = typeof(IPropertyBag).GUID;
                        object bagObj;
                        moniker.BindToStorage(null, null, ref bagGuid, out bagObj);
                        bag = (IPropertyBag)bagObj;

                        string name = ReadBagString(bag, "FriendlyName");
                        string path = ReadBagString(bag, "DevicePath");

                        if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(path))
                        {
                            result.Add(new CameraDeviceInfo
                            {
                                FriendlyName = name,
                                DevicePath = path
                            });
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        ReleaseCom(bag);
                        ReleaseCom(moniker);
                    }
                }
            }
            catch
            {
            }
            finally
            {
                ReleaseCom(enumMoniker);
                ReleaseCom(devEnum);
            }
            return result;
        }

        public static FocusRange GetFocusRange(string deviceName, string devicePath)
        {
            FocusRange range = null;
            WithCameraControl(deviceName, devicePath, cc =>
            {
                int min, max, step, def, caps;
                int hr = cc.GetRange(CameraControl_Focus, out min, out max, out step, out def, out caps);
                if (hr == 0)
                {
                    range = new FocusRange
                    {
                        Min = min,
                        Max = max,
                        Step = Math.Max(1, step),
                        Default = def,
                        SupportsAuto = (caps & CameraControl_Flags_Auto) != 0,
                        SupportsManual = (caps & CameraControl_Flags_Manual) != 0
                    };
                }
            });
            return range;
        }

        public static FocusState GetFocusState(string deviceName, string devicePath)
        {
            var state = new FocusState { Connected = false };
            string err = WithCameraControl(deviceName, devicePath, cc =>
            {
                int val, flags;
                int hr = cc.Get(CameraControl_Focus, out val, out flags);
                if (hr == 0)
                {
                    state.Connected = true;
                    state.Value = val;
                    state.IsAuto = (flags & CameraControl_Flags_Auto) != 0;
                }
                else
                {
                    state.Error = string.Format("Get falhou (0x{0:X8})", hr);
                }
            });
            if (!state.Connected && string.IsNullOrEmpty(state.Error))
                state.Error = err ?? "Câmera não encontrada";
            return state;
        }

        public static bool SetFocus(string deviceName, string devicePath, int value, bool manual, out string error)
        {
            bool ok = false;
            string innerErr = null;
            string bindErr = WithCameraControl(deviceName, devicePath, cc =>
            {
                int flags = manual ? CameraControl_Flags_Manual : CameraControl_Flags_Auto;
                int hr = cc.Set(CameraControl_Focus, value, flags);
                if (hr == 0)
                {
                    ok = true;
                }
                else
                {
                    innerErr = string.Format("Set falhou (0x{0:X8})", hr);
                }
            });
            error = ok ? null : (innerErr ?? bindErr ?? "Câmera não encontrada");
            return ok;
        }

        private static string WithCameraControl(string deviceName, string devicePath, Action<IAMCameraControl> action)
        {
            ICreateDevEnum devEnum = null;
            IEnumMoniker enumMoniker = null;
            try
            {
                Type enumType = Type.GetTypeFromCLSID(CLSID_SystemDeviceEnum);
                devEnum = (ICreateDevEnum)Activator.CreateInstance(enumType);
                Guid cat = CLSID_VideoInputDeviceCategory;
                int hr = devEnum.CreateClassEnumerator(ref cat, out enumMoniker, 0);
                if (hr != 0 || enumMoniker == null)
                    return "Nenhuma câmera encontrada";

                IMoniker[] monikers = new IMoniker[1];
                while (enumMoniker.Next(1, monikers, IntPtr.Zero) == 0)
                {
                    IMoniker moniker = monikers[0];
                    IPropertyBag bag = null;
                    object filterObj = null;
                    try
                    {
                        Guid bagGuid = typeof(IPropertyBag).GUID;
                        object bagObj;
                        moniker.BindToStorage(null, null, ref bagGuid, out bagObj);
                        bag = (IPropertyBag)bagObj;

                        string name = ReadBagString(bag, "FriendlyName");
                        string path = ReadBagString(bag, "DevicePath");

                        bool match = false;
                        if (!string.IsNullOrEmpty(devicePath) && string.Equals(path, devicePath, StringComparison.OrdinalIgnoreCase))
                            match = true;
                        else if (!string.IsNullOrEmpty(deviceName) && string.Equals(name, deviceName, StringComparison.OrdinalIgnoreCase))
                            match = true;
                        else if (string.IsNullOrEmpty(deviceName) && !string.IsNullOrEmpty(name) && name.IndexOf("C200", StringComparison.OrdinalIgnoreCase) >= 0)
                            match = true;

                        if (!match)
                            continue;

                        Guid filterGuid = IID_IBaseFilter;
                        moniker.BindToObject(null, null, ref filterGuid, out filterObj);
                        var camCtrl = filterObj as IAMCameraControl;
                        if (camCtrl == null)
                            return "Controle de foco UVC não suportado";

                        action(camCtrl);
                        return null;
                    }
                    catch (Exception ex)
                    {
                        return ex.Message;
                    }
                    finally
                    {
                        ReleaseCom(filterObj);
                        ReleaseCom(bag);
                        ReleaseCom(moniker);
                    }
                }
                return "Câmera desconectada";
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
            finally
            {
                ReleaseCom(enumMoniker);
                ReleaseCom(devEnum);
            }
        }

        private static string ReadBagString(IPropertyBag bag, string propName)
        {
            object obj;
            if (bag.Read(propName, out obj, IntPtr.Zero) == 0 && obj != null)
                return obj.ToString();
            return string.Empty;
        }

        private static void ReleaseCom(object obj)
        {
            if (obj != null && Marshal.IsComObject(obj))
            {
                try { Marshal.ReleaseComObject(obj); } catch { }
            }
        }
    }
}
