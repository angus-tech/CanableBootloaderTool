using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CanableBootloaderTool;

internal sealed class MainForm : Form
{
	private readonly ComboBox _devices = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Location = new Point(20, 119),
		Size = new Size(390, 30)
	};

	private readonly Button _refresh = new Button
	{
		Text = "刷新",
		Location = new Point(420, 118),
		Size = new Size(90, 30)
	};

	private readonly TextBox _firmwarePath = new TextBox
	{
		Location = new Point(20, 169),
		Size = new Size(390, 28),
		ReadOnly = true
	};

	private readonly ToolTip _firmwareTip = new ToolTip();
	private string _firmwareFullPath = string.Empty;

	private readonly Button _browseFirmware = new Button
	{
		Text = "浏览...",
		Location = new Point(420, 168),
		Size = new Size(90, 30)
	};

	private readonly Button _enterBootloader = new Button
	{
		Text = "进入 Bootloader",
		Location = new Point(20, 207),
		Size = new Size(490, 38),
		Enabled = false
	};

	private readonly Button _flashFirmware = new Button
	{
		Text = "刷写固件",
		Location = new Point(20, 252),
		Size = new Size(490, 38)
	};

	private readonly Button _startNormalBoot = new Button
	{
		Text = "正常启动",
		Location = new Point(20, 297),
		Size = new Size(490, 38)
	};

	private readonly ProgressBar _progress = new ProgressBar
	{
		Location = new Point(20, 345),
		Size = new Size(430, 22)
	};

	private readonly Label _progressPercent = new Label
	{
		AutoSize = false,
		Location = new Point(455, 345),
		Size = new Size(55, 22),
		TextAlign = ContentAlignment.MiddleRight,
		Text = "0%"
	};

	private readonly Label _status = new Label
	{
		AutoSize = false,
		Location = new Point(20, 380),
		Size = new Size(490, 55),
		Text = "正在查找 CANable-MKS..."
	};

	private readonly Label _connection = new Label
	{
		AutoSize = false,
		Location = new Point(20, 435),
		Size = new Size(490, 25),
		Text = "当前连接：未检测到设备"
	};

	public MainForm()
	{
		Text = "CANable-MKS Bootloader 工具 v1.9";
		ClientSize = new Size(530, 475);
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		StartPosition = FormStartPosition.CenterScreen;
		Controls.Add(new Label
		{
			AutoSize = true,
			Font = new Font(Font, FontStyle.Bold),
			Location = new Point(20, 18),
			Text = "CANable-MKS Bootloader"
		});
		Controls.Add(new Label
		{
			AutoSize = false,
			Location = new Point(20, 48),
			Size = new Size(490, 38),
			Text = "选择固件后可通过 STM32 Bootloader 刷写；完成后点击“正常启动”。"
		});
		Controls.Add(new Label
		{
			AutoSize = false,
			Location = new Point(20, 92),
			Size = new Size(60, 20),
			TextAlign = ContentAlignment.MiddleLeft,
			Text = "设备："
		});
		Controls.Add(_devices);
		Controls.Add(_refresh);
		Controls.Add(new Label
		{
			AutoSize = false,
			Location = new Point(20, 151),
			Size = new Size(60, 20),
			TextAlign = ContentAlignment.MiddleLeft,
			Text = "固件："
		});
		Controls.Add(_firmwarePath);
		Controls.Add(_browseFirmware);
		Controls.Add(_enterBootloader);
		Controls.Add(_flashFirmware);
		Controls.Add(_startNormalBoot);
		Controls.Add(_progress);
		Controls.Add(_progressPercent);
		Controls.Add(_status);
		Controls.Add(_connection);
		_refresh.Click += (object _, EventArgs _) =>
		{
			RefreshDevices();
		};
		_browseFirmware.Click += (object _, EventArgs _) =>
		{
			BrowseFirmware();
		};
		_enterBootloader.Click += (object _, EventArgs _) =>
		{
			EnterBootloader();
		};
		_flashFirmware.Click += (object _, EventArgs _) =>
		{
			FlashFirmware();
		};
		_startNormalBoot.Click += (object _, EventArgs _) =>
		{
			StartNormalBoot();
		};
		Shown += (object _, EventArgs _) =>
		{
			RefreshDevices();
		};
	}

	private void BrowseFirmware()
	{
		using OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "选择 STM32 固件",
			Filter = "支持的固件 (*.bin;*.hex;*.srec;*.s19;*.elf;*.stm32;*.tsv)|*.bin;*.hex;*.srec;*.s19;*.elf;*.stm32;*.tsv|所有文件 (*.*)|*.*",
			CheckFileExists = true
		};
		if (openFileDialog.ShowDialog(this) == DialogResult.OK)
		{
			_firmwareFullPath = openFileDialog.FileName;
			_firmwarePath.Text = Path.GetFileName(openFileDialog.FileName);
			_firmwareTip.SetToolTip(_firmwarePath, _firmwareFullPath);
		}
	}

	private void RefreshDevices()
	{
		string text = (_devices.SelectedItem as DeviceEntry)?.Path;
		_devices.Items.Clear();
		try
		{
			foreach (DeviceEntry item in UsbDeviceFinder.FindCanableDevices())
			{
				_devices.Items.Add(item);
			}
			IReadOnlyList<DeviceEntry> readOnlyList = UsbDeviceFinder.FindStm32BootloaderDevices();
			if (text != null)
			{
				for (int i = 0; i < _devices.Items.Count; i++)
				{
					if (((DeviceEntry)_devices.Items[i]).Path == text)
					{
						_devices.SelectedIndex = i;
						break;
					}
				}
			}
			if (_devices.SelectedIndex < 0 && _devices.Items.Count > 0)
			{
				_devices.SelectedIndex = 0;
			}
			_enterBootloader.Enabled = _devices.SelectedItem != null;
			SetConnectionStatus(readOnlyList.Count, _devices.Items.Count);
			MainForm mainForm = this;
			string text2;
			if (readOnlyList.Count > 0)
			{
				text2 = $"检测到 {readOnlyList.Count} 个 STM32 Bootloader。刷写完成后可点击“正常启动”。";
			}
			else
			{
				text2 = ((_devices.Items.Count == 0) ? "未发现 CANable-MKS。请确认设备已连接且 WinUSB 驱动正常。" : $"发现 {_devices.Items.Count} 台 CANable-MKS 设备。");
			}
			mainForm.SetStatus(text2, isError: false);
		}
		catch (Win32Exception ex)
		{
			SetStatus("枚举 USB 设备失败：" + ex.Message, isError: true);
		}
	}

	private async void StartNormalBoot()
	{
		try
		{
			IReadOnlyList<DeviceEntry> readOnlyList = UsbDeviceFinder.FindStm32BootloaderDevices();
			if (readOnlyList.Count == 0)
			{
				if (UsbDeviceFinder.FindCanableDevices().Count > 0)
				{
					SetStatus("CANable-MKS 已在正常固件模式，无需再次启动。", isError: false);
				}
				else
				{
					SetStatus("未发现 STM32 Bootloader。请确认设备已连接且处于 DFU 模式。", isError: true);
				}
			}
			else if (readOnlyList.Count > 1)
			{
				SetStatus("检测到多个 STM32 Bootloader，请只连接需要启动的设备。", isError: true);
			}
			else if (MessageBox.Show("将通过 STM32CubeProgrammer 执行 GO 0x08000000，启动已刷写的固件。请确认固件已成功烧录。继续吗？", "正常启动", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) == DialogResult.Yes)
			{
				_startNormalBoot.Enabled = false;
				_refresh.Enabled = false;
				_enterBootloader.Enabled = false;
				SetStatus("正在请求 STM32 Bootloader 启动固件...", isError: false);
				UsbDeviceFinder.StartApplicationWithCubeProgrammer();
				bool running = await Task.Run(() => UsbDeviceFinder.WaitForCanableApplication());
				RefreshDevices();
				SetStatus(running
					? "设备已退出 Bootloader 并启动 CANable 固件。"
					: "STM32CubeProgrammer 已发送 GO 命令，但未检测到 CANable 固件。请点击“刷新”。", !running);
			}
		}
		catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException || ex is IOException)
		{
			SetStatus("请求正常启动失败：" + ex.Message, isError: true);
		}
		finally
		{
			_refresh.Enabled = true;
			_enterBootloader.Enabled = _devices.SelectedItem != null;
			_startNormalBoot.Enabled = true;
		}
	}

	private async void FlashFirmware()
	{
		string text = _firmwareFullPath;
		if (string.IsNullOrWhiteSpace(text))
		{
			SetStatus("请先选择固件文件。", isError: true);
			return;
		}
		try
		{
			IReadOnlyList<DeviceEntry> readOnlyList = UsbDeviceFinder.FindStm32BootloaderDevices();
			if (readOnlyList.Count == 0)
			{
				SetStatus("未发现 STM32 Bootloader。请先点击“进入 Bootloader”并等待设备重新枚举。", isError: true);
			}
			else if (readOnlyList.Count > 1)
			{
				SetStatus("检测到多个 STM32 Bootloader，请只连接需要刷写的设备。", isError: true);
			}
			else if (MessageBox.Show("将向 STM32 Bootloader 刷写以下固件：\n" + Path.GetFileName(text) + "\n\nBIN 文件按 0x08000000 写入，其他支持格式使用文件内地址。继续吗？", "确认刷写固件", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) == DialogResult.Yes)
			{
				_flashFirmware.Enabled = false;
				_browseFirmware.Enabled = false;
				_refresh.Enabled = false;
				_enterBootloader.Enabled = false;
				_startNormalBoot.Enabled = false;
				SetStatus("正在刷写并校验固件，请勿拔出设备...", isError: false);

				var progress = new Progress<int>(percent =>
				{
					_progress.Style = ProgressBarStyle.Blocks;
					_progress.MarqueeAnimationSpeed = 0;
					_progress.Value = Math.Min(100, Math.Max(0, percent));
					_progressPercent.Text = _progress.Value + "%";
				});
				_progress.Value = 0;
				_progressPercent.Text = "0%";
				_progress.Style = ProgressBarStyle.Marquee;
				_progress.MarqueeAnimationSpeed = 30;

				await Task.Run(() => UsbDeviceFinder.FlashFirmwareWithCubeProgrammer(text, progress));
				SetStatus("固件刷写和校验完成。若设备仍在 DFU 模式，点击“正常启动”。", isError: false);
			}
		}
		catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException || ex is IOException)
		{
			SetStatus("固件刷写失败：" + ex.Message, isError: true);
			_progress.Style = ProgressBarStyle.Blocks;
			_progress.MarqueeAnimationSpeed = 0;
			_progress.Value = 0;
			_progressPercent.Text = "0%";
		}
		finally
		{
			_flashFirmware.Enabled = true;
			_browseFirmware.Enabled = true;
			_refresh.Enabled = true;
			_enterBootloader.Enabled = _devices.SelectedItem != null;
			_startNormalBoot.Enabled = true;
		}
	}

	private async void EnterBootloader()
	{
		if (!(_devices.SelectedItem is DeviceEntry deviceEntry) || MessageBox.Show(deviceEntry.Name + "\n\n设备将断开 CAN 并重启进入 STM32 Bootloader。继续吗？", "确认进入 Bootloader", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) != DialogResult.Yes)
		{
			return;
		}
		_enterBootloader.Enabled = false;
		_refresh.Enabled = false;
		SetStatus("正在发送 DFU DETACH...", isError: false);
		try
		{
			UsbDeviceFinder.SendDfuDetach(deviceEntry.Path);
			bool entered = await Task.Run(() => UsbDeviceFinder.WaitForBootloader());
			RefreshDevices();
			SetStatus(entered
				? "设备已进入 STM32 Bootloader，可以刷写固件。"
				: "命令已发送，但未检测到 STM32 Bootloader。请重新插拔设备后点击“刷新”。", !entered);
		}
		catch (Win32Exception ex) when (ex.NativeErrorCode == 31)
		{
			SetStatus("USB 传输失败：" + ex.Message, isError: true);
		}
		catch (Win32Exception ex2)
		{
			SetStatus("发送失败：" + ex2.Message, isError: true);
		}
		finally
		{
			_refresh.Enabled = true;
			_enterBootloader.Enabled = _devices.SelectedItem != null;
		}
	}

	private void SetConnectionStatus(int bootloaderCount, int canableCount)
	{
		if (bootloaderCount > 0 && canableCount == 0)
		{
			_connection.Text = "当前连接：STM32 Bootloader (VID_0483&PID_DF11)";
		}
		else if (canableCount > 0 && bootloaderCount == 0)
		{
			_connection.Text = "当前连接：CANable-MKS 正常固件 (VID_1D50&PID_606F)";
		}
		else if (bootloaderCount > 0 && canableCount > 0)
		{
			_connection.Text = "当前连接：CANable-MKS 正常固件 / STM32 Bootloader";
		}
		else
		{
			_connection.Text = "当前连接：未检测到设备";
		}
	}

	private void SetStatus(string text, bool isError)
	{
		_status.Text = text;
		_status.ForeColor = (isError ? Color.Firebrick : SystemColors.ControlText);
	}
}
