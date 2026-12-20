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
    internal ScenePresetBundle ForDevice()
    {
        var target=CatalogRuntime.Current;
        var doc=Document;
        var source=new Mx42SceneSnapshot(bundle.Snapshot);
        var adapted=source;
        for(int m=0;m<11;m++)
        {
            uint code=doc.GetEffect(m).Code;
            if(Catalog.IsPeqCode(code)&&target.EqModels!=7)
                throw new InvalidDataException("Parametric EQ requires a confirmed seven-model EQ profile. No write sent.");
            if(Catalog.UniversalEq(code,6)){
                if(target.EqModels==0)throw new InvalidDataException("EQ catalog not identified. Read an EQ NONE preset on the pedal before importing.");
                if(target.EqModels!=Catalog.EqModels)adapted=adapted.WithEqNone(m,target.EqModels);
            }
            var fileSlot=Catalog.Find(m,code)?.StereoSlot;
            var device=target.Find(m,code);
            if(DeviceSession.Current.Connected&&target.NeedsChorusDiscovery(m,code))
                throw new InvalidDataException($"Read a preset with {device?.Name} on the GP-200 first to confirm Stereo In support. No write sent.");
            if(fileSlot==device?.StereoSlot)continue;
            if(fileSlot.HasValue||device?.StereoSlot is not int index)
                throw new InvalidDataException($"Stereo In is not confirmed for block {m+1}. Read a preset using this chorus on the GP-200 before importing.");
            adapted=adapted.AddStereoInput(m,index);
        }
        // Wrap validates the resulting masks, capacity and identities against
        // the connected device. The validated source file is never rewritten.
        return ScenePresetBundle.Wrap(adapted==source?bundle:
            Mx42PresetBundle.Create(adapted.ApplySceneWords(doc,SceneLayout.LiveWords),adapted));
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
