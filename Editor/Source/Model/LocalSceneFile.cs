using System.Text.Json;
namespace Gp200.Replica;

// Scope the existing PRST, Scene and SC10 validators to this file. Opening a
// document must never teach the connected device a CAB map or capabilities.
internal sealed class LocalSceneFile
{
    readonly DeviceSession context=new();
    readonly byte[] original;
    readonly Mx42PresetBundle bundle;
    bool envelope;
    internal Catalog Catalog=>context.Catalog;
    internal PresetDocument Document=>new(bundle.LivePreset);

    internal LocalSceneFile(string path)
    {
        if(new FileInfo(path).Length>128*1024)throw new InvalidDataException("Scene file exceeds 128 KiB.");
        original=File.ReadAllBytes(path);
        using var scope=context.Enter();
        using var reader=new StreamReader(new MemoryStream(original));
        bundle=ScenePresetBundle.Parse(reader.ReadToEnd(),this).Mx42!;
    }
    internal void Prepare(Mx42PresetBundle raw,bool wrapped)
    {
        if(raw.LivePreset==null||raw.Snapshot==null)throw new InvalidDataException("Incomplete Scene file.");
        Catalog.ConfigureSceneFile(new(raw.LivePreset),new(raw.Snapshot));
        envelope=wrapped;
    }
    internal void Export(PresetDocument document,string path)
    {
        using var scope=context.Enter();
        byte[] bytes=original;
        if(!document.ToBytes().AsSpan().SequenceEqual(bundle.LivePreset))
        {
            var before=Document;
            if(!before.Chain.SequenceEqual(document.Chain)||before.FxLoopMode!=document.FxLoopMode||
               !before.RoutingRaw.SequenceEqual(document.RoutingRaw)||
               Enumerable.Range(0,11).Any(i=>before.GetEffect(i).Code!=document.GetEffect(i).Code))
                throw new InvalidOperationException("The block layout changed. Export a PRST or restore the original layout to keep Scenes.");
            var snapshot=new Mx42SceneSnapshot(bundle.Snapshot);
            var updated=Mx42PresetBundle.Create(document,snapshot.WithLocalEdits(before,document));
            updated.Validate();
            bytes=envelope?JsonSerializer.SerializeToUtf8Bytes(ScenePresetBundle.Wrap(updated)):JsonSerializer.SerializeToUtf8Bytes(updated);
        }
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        stream.Write(bytes);
    }
}
