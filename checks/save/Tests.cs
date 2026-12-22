using System;
using System.IO;
using ManualSaveMod;
class Test {
    static string a="fake.sav", b="fake.sav.manual", bak="fake.sav.before-manual";
    static void Assert(bool value,string name) {if(!value)throw new Exception(name);Console.WriteLine("PASS "+name);}
    static void MustFail(Action test,string name){try {test();}catch(IOException){Console.WriteLine("PASS "+name);return;}catch(InvalidDataException){Console.WriteLine("PASS "+name);return;}throw new Exception(name);}
    static void Main(){
        string dir=Path.Combine(Environment.CurrentDirectory,"fake-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);Environment.CurrentDirectory=dir;
        File.WriteAllText(a,"first");
        ManualFiles.ReplaceWithCopy(a,b,null);
        Assert(File.ReadAllText(b)=="first","initial save");
        File.WriteAllText(a,"second");
        MustFail(()=>ManualFiles.ReplaceWithCopy(a,b,p=>{throw new IOException("injected");}),"staged write failure propagated");
        Assert(File.ReadAllText(b)=="first","old manual copy retained");
        MustFail(()=>ManualFiles.ReplaceWithCopy("missing",b,null),"missing source");
        File.WriteAllText("empty","");
        MustFail(()=>ManualFiles.ReplaceWithCopy("empty",b,null),"empty source");
        ManualFiles.ReplaceWithCopy(a,b,null);
        Assert(File.ReadAllText(b)=="second","update existing save");
        File.WriteAllText(a,"newest");
        MustFail(()=>ManualFiles.ReplaceWithCopy(b,a,p=>File.WriteAllText(p,""),bak),"empty staged file refused");
        MustFail(()=>ManualFiles.ReplaceWithCopy(b,a,p=>{File.Delete(p);throw new InvalidDataException();},bak),"interrupted upgrade");
        Assert(File.ReadAllText(a)=="newest"&&File.ReadAllText(b)=="second","both copies kept");
        ManualFiles.ReplaceWithCopy(b,a,p=>File.AppendAllText(p," converted"),bak);
        Assert(File.ReadAllText(a)=="second converted"&&File.ReadAllText(b)=="second"&&File.ReadAllText(bak)=="newest","backup before restore");
        File.WriteAllText(a,"another run");
        ManualFiles.ReplaceWithCopy(b,a,null,bak);
        Assert(File.ReadAllText(a)=="second"&&File.ReadAllText(bak)=="another run","backup repeated restore");
        File.WriteAllText(a,"current progress");
        using (var draft = new ManualFiles.StagedCopy(b,a,p=>File.AppendAllText(p," staged")))
        {
            Assert(File.ReadAllText(a)=="current progress","staging leaves the live slot untouched");
            Assert(File.ReadAllText(b)=="second","upgrade never mutates manual source");
        }
        Assert(File.ReadAllText(a)=="current progress"&&File.ReadAllText(bak)=="another run","cancel leaves slot and recovery file alone");
        Assert(Directory.GetFiles(".","*.tmp").Length==0,"cancel removes temporary copy");
        using (var draft = new ManualFiles.StagedCopy(b,a,null))
        {
            File.WriteAllText(a,"newer progress");
            draft.Commit(bak);
            Assert(File.ReadAllText(a)=="second"&&File.ReadAllText(bak)=="newer progress","backup taken on commit");
            bool rejected=false;
            try { draft.Commit(bak); } catch(ObjectDisposedException) { rejected=true; }
            Assert(rejected,"a restore cannot be committed twice");
        }
        ManualFiles.ArchiveDeletedSlot(b);
        Assert(!File.Exists(b)&&Directory.GetFiles(".",b+".deleted-*").Length==1,"slot deletion archives manual copy");
        Assert(Directory.GetFiles(".","*.tmp").Length==0,"temporary files cleaned");
    }
}
