namespace CanableBootloaderTool;

internal sealed class DeviceEntry
{
	public string Name { get; }

	public string Path { get; }

	public DeviceEntry(string name, string path)
	{
		Name = name;
		Path = path;
	}

	public override string ToString()
	{
		return Name;
	}
}
