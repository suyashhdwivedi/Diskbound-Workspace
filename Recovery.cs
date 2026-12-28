using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Xml.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;

sealed partial class OfficeDesk {
    private readonly string draftId = Guid.NewGuid().ToString("N");
    private int generation;
    private long revision, checkpointRevision;
    private void MarkEdited(string part) {
        revision++;
        changed.Add(part);
    }
    internal string DraftPath { get { return draft; } }
    private bool writingDraft;
    private string draft;
    private FileStream lease;

    internal static string RecoveryFolder {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Diskbound","Recovery"); }
    }

    internal void ClearDraft() {
        generation++;
        if (draft == null) return;
        if (lease != null) lease.Dispose();
        lease = null;
        try {
            File.Delete(draft);
            File.Delete(draft + ".lock");
        } catch (IOException) {} catch (UnauthorizedAccessException) {}
        draft = null;
    }

    internal async Task Checkpoint(string folder) {
        if (!Dirty || writingDraft || checkpointRevision==revision) return;
        writingDraft = true;
        int version = generation;
        string temporary = null;
        try {
            FlushVisual();
            long captured=revision;
            Directory.CreateDirectory(folder);
            if (draft == null) {
                string name = Path.GetFileNameWithoutExtension(path);
                string candidate = Path.Combine(folder,name.Substring(0,Math.Min(55,name.Length))+"_"+draftId+ext);
                lease = File.Open(candidate+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
                draft = candidate;
            }
            temporary = draft + ".partial" + ext;
            string source = path;
            DateTime originalStamp = stamp;
            var xml = parts.ToDictionary(pair=>pair.Key,pair=>new XDocument(pair.Value));
            var images = mediaBytes.ToDictionary(pair=>pair.Key,pair=>pair.Value);
            var dropped = new HashSet<string>(removedParts,StringComparer.OrdinalIgnoreCase);
            await Task.Run(()=>WritePackage(source,originalStamp,temporary,xml,images,dropped));
            if (version != generation) return;
            if (File.Exists(draft)) File.Replace(temporary,draft,null);
            else File.Move(temporary,draft);
            checkpointRevision=captured;
        } catch (Exception error) {
            if (version == generation) {
                status.Text = "Recovery copy failed. "+error.Message;
                if (hint != null) hint.Text = status.Text;
            }
        } finally {
            writingDraft = false;
            if (temporary != null) {
                try { File.Delete(temporary); } catch (IOException) {} catch (UnauthorizedAccessException) {}
            }
        }
    }

    static void WritePackage(string source, DateTime expected, string temporary,
                             Dictionary<string,XDocument> xml, Dictionary<string,byte[]> images, HashSet<string> removed=null) {
        using (var original = ZipFile.OpenRead(source)) {
            if (File.GetLastWriteTimeUtc(source)!=expected) throw new IOException("Original changed. Reopen it before saving.");
            if (original.Entries.Any(e=>e.FullName.StartsWith("_xmlsignatures/",StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Cannot edit a digitally signed package.");
            if (original.Entries.GroupBy(e=>e.FullName,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))
                throw new IOException("Duplicate document parts. Save cancelled.");
            using (var output=ZipFile.Open(temporary,ZipArchiveMode.Create)) {
                foreach (var image in images.Where(p=>original.GetEntry(p.Key)==null))
                    using (var stream=output.CreateEntry(image.Key).Open()) stream.Write(image.Value,0,image.Value.Length);
                foreach (var part in xml.Where(p=>original.GetEntry(p.Key)==null))
                    using (var stream=output.CreateEntry(part.Key).Open()) part.Value.Save(stream,SaveOptions.DisableFormatting);
                foreach (var entry in original.Entries) {
                    if (removed!=null && removed.Contains(entry.FullName)) continue;
                    XDocument document;
                    using (var stream=output.CreateEntry(entry.FullName).Open()) {
                        if (xml.TryGetValue(entry.FullName,out document) && !XNode.DeepEquals(Office.Read(entry),document))
                            document.Save(stream,SaveOptions.DisableFormatting);
                        else using (var input=entry.Open()) input.CopyTo(stream);
                    }
                }
            }
            using (var saved=ZipFile.OpenRead(temporary)) {
                foreach (var entry in original.Entries) {
                    if (removed!=null && removed.Contains(entry.FullName)) continue;
                    var copy=saved.GetEntry(entry.FullName);
                    if (copy==null) throw new IOException("Missing component. Save cancelled.");
                    if (xml.ContainsKey(entry.FullName)) continue;
                    if (entry.Length!=copy.Length || !Digest(entry).SequenceEqual(Digest(copy)))
                        throw new IOException("An embedded component changed. Save cancelled.");
                }
            }
        }
        Office.Open(temporary);
    }

    static byte[] Digest(ZipArchiveEntry entry) {
        using (var hash=System.Security.Cryptography.SHA256.Create())
        using (var stream=entry.Open()) return hash.ComputeHash(stream);
    }

    string CompatibilityRisks() {
        var risks=new SortedSet<string>();
        using (var package=ZipFile.OpenRead(path)) {
            foreach (var entry in package.Entries) {
                string name=entry.FullName.ToLowerInvariant();
                if (name.Contains("/charts/")) risks.Add("charts");
                if (name.Contains("/pivot")) risks.Add("pivot tables");
                if (name.Contains("/embeddings/")) risks.Add("embedded objects");
                if (name.Contains("/comments")) risks.Add("comments");
                if (name.Contains("/externallinks/")) risks.Add("external links");
                if (name.Contains("/diagrams/")) risks.Add("diagrams");
            }
        }
        foreach (var node in parts.Values.SelectMany(d=>d.Descendants())) {
            switch (node.Name.LocalName) {
                case "timing": risks.Add("animations"); break;
                case "ins": case "del": risks.Add("tracked changes"); break;
                case "fldChar": case "fldSimple": risks.Add("fields"); break;
                case "conditionalFormatting": risks.Add("conditional formatting"); break;
                case "mergeCells": risks.Add("merged cells"); break;
                case "f": risks.Add("formulas and cached results"); break;
                case "hyperlink": risks.Add("links"); break;
                case "grpSp": risks.Add("grouped objects"); break;
            }
        }
        return string.Join(", ",risks);
    }
}

partial class Studio {
    void StartRecovery() {
        var timer = new DispatcherTimer { Interval=TimeSpan.FromSeconds(30) };
        timer.Tick+=async(sender,args)=>{
            
                await Task.WhenAll(tabs.Items.Cast<Document>().Where(d=>d.Desk!=null).Select(d=>d.Desk.Checkpoint(OfficeDesk.RecoveryFolder)).ToArray());
        };
        window.Closed+=(sender,args)=>timer.Stop();
        timer.Start();
        ReviewDrafts(window,false);
    }
    void ReviewDrafts(Window owner,bool manual) {
        var folder=OfficeDesk.RecoveryFolder;
        bool found=false;
        if(manual && !Directory.Exists(folder)){
            MessageBox.Show(owner,"No closed Office drafts to review.","Recovery");
            return;
        }
        if (!Directory.Exists(folder)||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0) return;
        try {
            foreach (string file in Directory.GetFiles(folder).Where(Office.Supports)) {
                string name=Path.GetFileNameWithoutExtension(file);
                int separator=name.LastIndexOf('_');
                Guid id;
                if (separator<0 || !Guid.TryParseExact(name.Substring(separator+1),"N",out id)) continue;
                try {
                    if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0 ||
                       (File.Exists(file+".lock")&&(File.GetAttributes(file+".lock")&FileAttributes.ReparsePoint)!=0))continue;
                    using (File.Open(file+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)) {
                        if (!File.Exists(file)) continue;
                        string label=name.Substring(0,separator)+Path.GetExtension(file);
                        found=true;
                        var answer=MessageBox.Show(owner,"Recover "+label+" from "+File.GetLastWriteTime(file).ToString("g")+"?\n\nYes saves a separate copy. No lets you discard the draft after confirmation. Cancel keeps it for next launch.","Recover Office edits",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
                        if (answer==MessageBoxResult.Cancel) continue;
                        if (answer==MessageBoxResult.Yes) {
                            var dialog=new Microsoft.Win32.SaveFileDialog {
                                FileName=name.Substring(0,separator)+" - recovered"+Path.GetExtension(file),
                                InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                                Filter="Recovered document|*"+Path.GetExtension(file),OverwritePrompt=false
                            };
                            if (dialog.ShowDialog(owner)!=true) continue;
                            if (!string.Equals(Path.GetExtension(dialog.FileName),Path.GetExtension(file),StringComparison.OrdinalIgnoreCase)||File.Exists(dialog.FileName)) {
                                MessageBox.Show(owner,"Choose a new filename with the original extension next time. The recovery copy was kept.");
                                continue;
                            }
                            File.Copy(file,dialog.FileName,false);
                            Remember(dialog.FileName);
                        }
                        if(answer==MessageBoxResult.No &&
                           MessageBox.Show(owner,"Permanently discard the recovery copy of "+label+"? Your original document will stay on disk.",
                            "Discard recovery copy",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) continue;
                        File.Delete(file);
                    }
                    File.Delete(file+".lock");
                } catch (IOException ex) { if ((ex.HResult & 65535)!=32) Status(ex.Message); }
            }
            if(manual && !found) MessageBox.Show(owner,"No closed Office drafts to review.","Recovery");
        } catch (Exception error) {
            if(manual)MessageBox.Show(owner,error.Message,"Recovery unavailable");
            else Status("Recovery unavailable. "+error.Message);
        }
    }
}

