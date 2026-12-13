// Draws the plugin's pictures with the plugin's own ring renderer.
//
//   dotnet run --project tools/Images -- icon          package/metadata/Icon256x256.png

using RexKeypad.Images;

var root = FindRoot();
switch (args.FirstOrDefault())
{
    case "icon":
        Icon.Write(root);
        return 0;
    default:
        Console.Error.WriteLine("usage: dotnet run --project tools/Images -- icon");
        return 2;
}

// The repository root, wherever the tool is run from inside it.
static string FindRoot()
{
    for (var dir = new DirectoryInfo(Environment.CurrentDirectory); dir is not null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "RexKeypad.slnx"))) return dir.FullName;
    }
    throw new InvalidOperationException("run this from inside the rex-logi-plugin repository");
}
