using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace CanableBootloaderTool;

internal static class UsbDeviceFinder
{
	private struct SpDeviceInterfaceData
	{
		public uint Size;

		public Guid InterfaceClassGuid;

		public uint Flags;

		public IntPtr Reserved;
	}

	[StructLayout(LayoutKind.Sequential, Pack = 1)]
	private struct WinUsbSetupPacket
	{
		public byte RequestType;

		public byte Request;

		public ushort Value;

		public ushort Index;

		public ushort Length;
	}

	private sealed class SafeWinUsbHandle : SafeHandleZeroOrMinusOneIsInvalid
	{
		public SafeWinUsbHandle()
			: base(ownsHandle: true)
		{
		}

		protected override bool ReleaseHandle()
		{
			return WinUsbFree(handle);
		}
	}

	private static readonly Guid DfuInterfaceGuid = new Guid("c15b4308-04d3-11e6-b3ea-6057189e6443");

	private static readonly Guid Stm32BootloaderInterfaceGuid = new Guid("01105872-bf45-43be-8b67-3c0f2b8cf0d9");

	private static readonly Regex ProgressRegex = new Regex(@"\b(100|[1-9]?\d)\s*%", RegexOptions.Compiled);

	private const string DfuInterfacePathToken = "&MI_01";

	private const string CanableDeviceId = "VID_1D50&PID_606F";

	private const string Stm32BootloaderDeviceId = "VID_0483&PID_DF11";

	private const uint DigcfPresent = 2u;

	private const uint DigcfDeviceInterface = 16u;

	private const uint GenericRead = 2147483648u;

	private const uint GenericWrite = 1073741824u;

	private const uint FileShareRead = 1u;

	private const uint FileShareWrite = 2u;

	private const uint OpenExisting = 3u;

	private const uint FileAttributeNormal = 128u;

	private const uint FileFlagOverlapped = 1073741824u;

	public static IReadOnlyList<DeviceEntry> FindCanableDevices()
	{
		return FindInterfacePaths(DfuInterfaceGuid, (string path) => path.IndexOf("VID_1D50&PID_606F", StringComparison.OrdinalIgnoreCase) >= 0 && path.IndexOf("&MI_01", StringComparison.OrdinalIgnoreCase) >= 0).Select((string path, int index) => new DeviceEntry($"CANable-MKS Firmware Update ({index + 1})", path)).ToArray();
	}

	public static IReadOnlyList<DeviceEntry> FindStm32BootloaderDevices()
	{
		return FindInterfacePaths(Stm32BootloaderInterfaceGuid, (string path) => path.IndexOf("VID_0483&PID_DF11", StringComparison.OrdinalIgnoreCase) >= 0).Select((string path, int index) => new DeviceEntry($"STM32 Bootloader ({index + 1})", path)).ToArray();
	}

	public static bool WaitForBootloader(int timeoutMs = 5000)
	{
		var stopwatch = Stopwatch.StartNew();
		while (stopwatch.ElapsedMilliseconds < timeoutMs)
		{
			if (FindStm32BootloaderDevices().Count > 0)
			{
				return true;
			}
			Thread.Sleep(250);
		}
		return false;
	}

	public static bool WaitForCanableApplication(int timeoutMs = 5000)
	{
		var stopwatch = Stopwatch.StartNew();
		while (stopwatch.ElapsedMilliseconds < timeoutMs)
		{
			if (FindCanableDevices().Count > 0)
			{
				return true;
			}
			Thread.Sleep(250);
		}
		return false;
	}

	public static void SendDfuDetach(string devicePath)
	{
		using SafeFileHandle safeFileHandle = CreateFile(devicePath, 3221225472u, 3u, IntPtr.Zero, 3u, 1073741952u, IntPtr.Zero);
		if (safeFileHandle.IsInvalid)
		{
			throw CreateOperationError("打开 USB 设备接口失败");
		}
		if (!WinUsbInitialize(safeFileHandle, out SafeWinUsbHandle interfaceHandle))
		{
			throw CreateOperationError("WinUSB 初始化失败");
		}
		using (interfaceHandle)
		{
			IntPtr intPtr = Marshal.AllocHGlobal(6);
			try
			{
				WinUsbSetupPacket setupPacket = new WinUsbSetupPacket
				{
					RequestType = 161,
					Request = 3,
					Value = 0,
					Index = 1,
					Length = 6
				};
				if (!WinUsbControlTransfer(interfaceHandle, setupPacket, intPtr, 6u, out var lengthTransferred, IntPtr.Zero))
				{
					throw CreateOperationError("DFU GETSTATUS 接口检测失败");
				}
				if (lengthTransferred != 6)
				{
					throw new Win32Exception(31, $"DFU GETSTATUS 响应长度异常：收到 {lengthTransferred} 字节");
				}
			}
			finally
			{
				Marshal.FreeHGlobal(intPtr);
			}
			WinUsbSetupPacket setupPacket2 = new WinUsbSetupPacket
			{
				RequestType = 33,
				Request = 0,
				Value = 1000,
				Index = 1,
				Length = 0
			};
			if (!WinUsbControlTransfer(interfaceHandle, setupPacket2, IntPtr.Zero, 0u, out var _, IntPtr.Zero))
			{
				throw CreateOperationError("DFU DETACH 请求失败");
			}
		}
	}

	public static void StartApplicationWithCubeProgrammer()
	{
		RunCubeProgrammer("-c port=usb1 -g 0x08000000", "GO");
	}

	public static void FlashFirmwareWithCubeProgrammer(string firmwarePath, IProgress<int> progress)
	{
		string text = Path.GetExtension(firmwarePath).ToLowerInvariant();
		if (!new string[7] { ".bin", ".hex", ".srec", ".s19", ".elf", ".stm32", ".tsv" }.Contains(text, StringComparer.Ordinal))
		{
			throw new InvalidOperationException("不支持的固件格式：" + text);
		}
		string text2 = ((text == ".bin") ? " 0x08000000" : string.Empty);
		RunCubeProgrammer("-c port=usb1 -d " + QuoteArgument(firmwarePath) + text2 + " -v", "固件刷写和校验", progress);
	}

	private static void RunCubeProgrammer(string arguments, string operation, IProgress<int> progress = null)
	{
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "STMicroelectronics", "STM32Cube", "STM32CubeProgrammer", "bin", "STM32_Programmer_CLI.exe");
		if (!File.Exists(text))
		{
			throw new FileNotFoundException("未找到 STM32CubeProgrammer CLI，请安装 STM32CubeProgrammer。", text);
		}
		var output = new StringBuilder();
		var error = new StringBuilder();
		using Process process = Process.Start(new ProcessStartInfo
		{
			FileName = text,
			Arguments = arguments,
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		}) ?? throw new InvalidOperationException("无法启动 STM32CubeProgrammer CLI。");
		process.OutputDataReceived += (_, e) =>
		{
			if (e.Data == null)
			{
				return;
			}
			output.AppendLine(e.Data);
			if (progress != null && TryParseProgress(e.Data, out int percent))
			{
				progress.Report(percent);
			}
		};
		process.ErrorDataReceived += (_, e) =>
		{
			if (e.Data != null)
			{
				error.AppendLine(e.Data);
			}
		};
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();
		process.WaitForExit();
		process.WaitForExit(1000);
		if (progress != null && process.ExitCode == 0)
		{
			progress.Report(100);
		}
		if (process.ExitCode != 0)
		{
			string details = (output.ToString() + Environment.NewLine + error.ToString()).Trim();
			throw new InvalidOperationException($"STM32CubeProgrammer {operation} 失败（退出码 {process.ExitCode}）。{Environment.NewLine}{details}");
		}
	}

	private static bool TryParseProgress(string line, out int percent)
	{
		percent = 0;
		if (string.IsNullOrWhiteSpace(line) || line.IndexOf('%') < 0)
		{
			return false;
		}
		MatchCollection matches = ProgressRegex.Matches(line);
		int best = -1;
		foreach (Match match in matches)
		{
			if (int.TryParse(match.Groups[1].Value, out int value) && value >= 0 && value <= 100 && value > best)
			{
				best = value;
			}
		}
		percent = best;
		return best >= 0;
	}

	private static string QuoteArgument(string value)
	{
		return "\"" + value.Replace("\"", "\\\"") + "\"";
	}

	private static IReadOnlyList<string> FindInterfacePaths(Guid interfaceGuid, Func<string, bool> matches)
	{
		IntPtr intPtr = SetupDiGetClassDevs(ref interfaceGuid, null, IntPtr.Zero, 18u);
		if (intPtr == new IntPtr(-1))
		{
			throw new Win32Exception(Marshal.GetLastWin32Error());
		}
		try
		{
			List<string> list = new List<string>();
			uint num = 0u;
			while (true)
			{
				SpDeviceInterfaceData deviceInterfaceData = new SpDeviceInterfaceData
				{
					Size = (uint)Marshal.SizeOf<SpDeviceInterfaceData>()
				};
				if (!SetupDiEnumDeviceInterfaces(intPtr, IntPtr.Zero, ref interfaceGuid, num, ref deviceInterfaceData))
				{
					break;
				}
				SetupDiGetDeviceInterfaceDetail(intPtr, ref deviceInterfaceData, IntPtr.Zero, 0u, out var requiredSize, IntPtr.Zero);
				if (requiredSize != 0)
				{
					IntPtr intPtr2 = Marshal.AllocHGlobal(checked((int)requiredSize));
					try
					{
						Marshal.WriteInt32(intPtr2, (IntPtr.Size == 8) ? 8 : 6);
						if (!SetupDiGetDeviceInterfaceDetail(intPtr, ref deviceInterfaceData, intPtr2, requiredSize, out var _, IntPtr.Zero))
						{
							throw new Win32Exception(Marshal.GetLastWin32Error());
						}
						string text = Marshal.PtrToStringUni(IntPtr.Add(intPtr2, 4));
						if (text != null && matches(text))
						{
							list.Add(text);
						}
					}
					finally
					{
						Marshal.FreeHGlobal(intPtr2);
					}
				}
				num++;
			}
			int lastWin32Error = Marshal.GetLastWin32Error();
			if (lastWin32Error != 259)
			{
				throw new Win32Exception(lastWin32Error);
			}
			return list;
		}
		finally
		{
			SetupDiDestroyDeviceInfoList(intPtr);
		}
	}

	private static Win32Exception CreateOperationError(string operation)
	{
		int lastWin32Error = Marshal.GetLastWin32Error();
		string message = new Win32Exception(lastWin32Error).Message;
		return new Win32Exception(lastWin32Error, $"{operation}（错误 {lastWin32Error}：{message}）");
	}

	[DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, string enumerator, IntPtr hwndParent, uint flags);

	[DllImport("setupapi.dll", SetLastError = true)]
	private static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SpDeviceInterfaceData deviceInterfaceData);

	[DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SpDeviceInterfaceData deviceInterfaceData, IntPtr deviceInterfaceDetailData, uint deviceInterfaceDetailDataSize, out uint requiredSize, IntPtr deviceInfoData);

	[DllImport("setupapi.dll", SetLastError = true)]
	private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

	[DllImport("winusb.dll", EntryPoint = "WinUsb_Initialize", SetLastError = true)]
	private static extern bool WinUsbInitialize(SafeFileHandle deviceHandle, out SafeWinUsbHandle interfaceHandle);

	[DllImport("winusb.dll", EntryPoint = "WinUsb_ControlTransfer", SetLastError = true)]
	private static extern bool WinUsbControlTransfer(SafeWinUsbHandle interfaceHandle, WinUsbSetupPacket setupPacket, IntPtr buffer, uint bufferLength, out uint lengthTransferred, IntPtr overlapped);

	[DllImport("winusb.dll", EntryPoint = "WinUsb_Free", SetLastError = true)]
	private static extern bool WinUsbFree(IntPtr interfaceHandle);
}
