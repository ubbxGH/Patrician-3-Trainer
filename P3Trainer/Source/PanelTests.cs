// Compile with /main:PanelTests alongside ControlPanel.cs and PanelText.cs.
// All settings and status samples are private to this test run.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Windows.Forms;

static class PanelTests {
    [STAThread]
    static int Main(string[] args) {
        try {
            FleetPanel.CheckPanel(args.Length==0?null:args[0]);
            return 0;
        } catch(Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}

sealed partial class FleetPanel {
    static void Check(bool ok,string message) {
        if(!ok)throw new InvalidOperationException(message);
    }
    void SelectLanguage(int index) {
        languages[index].Checked=true;
        Check(ui.Index==index && Text.Contains(ui.Trainer) && apply.Text==ui.Apply,"Language change");
        for(int i=0;i<languages.Length;i++)
            Check(languages[i].Checked==(i==index),"Language selection");
        for(int i=0;i<features.Length;i++)
            Check(features[i].toggle.AccessibleName.Contains(ui.Names[i]),"Switch "+i);
        for(int i=0;i<editors.Length;i++) {
            Check(editors[i].input.AccessibleName.Contains(ui.Fields[i]),"Editor "+i);
            Check(editors[i].input.AccessibleDescription.Contains(ui.Notes[i]),"Hint "+i);
        }
    }
    static void CreateHandles(Control parent) {
        // DrawToBitmap needs native handles even when the window stays hidden.
        foreach(Control c in parent.Controls) {
            Check(c.Handle!=IntPtr.Zero,"Missing control handle");
            CreateHandles(c);
        }
    }
    void Snapshot(string output,string suffix) {
        CreateHandles(this);
        using(var bitmap=new Bitmap(Width,Height)) {
            DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));
            if(output==null)return;
            Directory.CreateDirectory(output);
            var client=new Rectangle(PointToScreen(Point.Empty).X-Left,PointToScreen(Point.Empty).Y-Top,
                ClientSize.Width,ClientSize.Height);
            using(var image=bitmap.Clone(client,bitmap.PixelFormat))
                image.Save(Path.Combine(output,"panel-"+PanelText.Codes[ui.Index]+suffix+".png"),ImageFormat.Png);
        }
    }
    void CheckStatus(string output) {
        using(var map=MemoryMappedFile.CreateNew(statusName,260))
        using(var view=map.CreateViewAccessor()) {
            int[] data=new int[65];
            data[0]=0x50335431;data[1]=2;
            Action sample=delegate{view.WriteArray(0,data,0,data.Length);ReadStatus();};
            sample();Check(line==ui.Inactive && info==ui.Conflict,"Conflict");
            data[1]=3;sample();Check(info==ui.InitFailed,"Initialization");
            data[1]=1;sample();Check(line==ui.Restart,"Old plugin");
            data[17]=11;sample();Check(line==ui.Loaded && info==ui.SoloOnly,"Loaded");
            data[2]=1;data[3]=mask;sample();Check(line==ui.Syncing,"Sync");
            data[38]=1;sample();Check(line==ui.Invalid,"Invalid values");
            data[38]=0;data[4]=18;data[5]=4;data[6]=5000000;
            data[9]=92040;data[18]=500000;data[50]=24;data[51]=24;
            data[53]=17;data[54]=1;data[55]=12;data[63]=3;
            Array.Copy(saved,0,data,30,Store);
            data[48]=saved[Store];
            Array.Copy(saved,Defense,data,58,saved.Length-Defense);
            sample();Check(line==ui.LastData && storage.Contains(ui.Format(ui.LastWarehouse,92040,500000)),"Paused");
            data[16]++;sample();
            Check(line==ui.Connected && info==ui.Format(ui.Stats,18,4,5000000) && fleet.Contains("24 / 24"),"Live");
            Check(storage.Contains(ui.Format(ui.Warehouse,92040,500000)),"Localized storage");
            if(output!=null)Snapshot(output,"-sample");
            int before=mask;
            mask&=~512;data[3]=mask;data[18]=500;sample();
            Check(overCapacity && storage.EndsWith(ui.Rent),"Rent warning");
            mask=0;data[3]=0;data[4]=0;sample();
            Check(line==ui.Off && fleet.Contains(ui.NoShips),"All off");
            mask=before;
        }
        ReadStatus();
    }
    static void CheckDrafts(string folder,string name) {
        using(var p=new FleetPanel(folder,name,1)) {
            p.SelectLanguage(2);
            string values=p.ReadValues(),config=p.ReadValues(ConfigKey);
            p.editors[Cash].input.Text="1.234.567";
            p.editors[Sight].input.Text="1,25";
            p.editors[Defense].input.Text="1001";
            Check(p.invalid && p.hint.Contains(p.ui.Fields[Defense]),"German integer error");
            p.SelectLanguage(1);
            Check(p.editors[Cash].input.Text=="1,234,567" && p.editors[Sight].input.Text=="1.25","Draft formatting");
            Check(p.invalid && p.editors[Defense].input.Text=="1001" && p.hint.Contains(p.ui.Fields[Defense]),"Invalid draft");
            p.editors[Defense].input.Text="150";p.editors[Sight].input.Text="100.01";
            p.SelectLanguage(0);
            Check(p.invalid && p.hint==p.ui.Format(p.ui.SightError,p.Range(Sight)),"Sight error");
            p.editors[Sight].input.Text="1.25";
            p.SelectLanguage(2);
            Check(!p.invalid && p.dirty && p.ReadValues()==values && p.ReadValues(ConfigKey)==config,"No implicit commit");
            Check(p.ApplyValues(AllRows) && !p.dirty && p.hint==p.ui.Saved,"Apply");
            Check(p.ReadValues()=="1234567,100,100,50,200,10,100,1.25,1000,150,100,100,100,100","Invariant serialization");
        }
        using(var p=new FleetPanel(folder,name,1)) {
            Check(p.ui.Index==2 && p.editors[Cash].input.Text=="1.234.567" && p.editors[Sight].input.Text=="1,25","Restart");
            p.Change(0,AllRows);
            p.editors[Sight].input.Text="1,75";p.editors[Cash].input.Text="500";
            p.Change(SightBit,owners[Sight]);
            Check(p.mask==SightBit && p.saved[Sight]==175 && p.saved[Cash]==1234567 && p.dirty,"Per-row commit");
            p.SelectLanguage(1);
            Check(p.ReadValues(ConfigKey)==SightBit.ToString(Inv),"Preserve switches");
            int n;
            foreach(string bad in new[]{"0","100,01","1,002","1.2,3","1.","-3","2e1",""})
                Check(!Parse(Sight,bad,out n,p.ui.Numbers),"Accepted "+bad);
            Check(!Parse(Sight,"1,5",out n),"INI must use decimal point");
            Check(!Parse(Cash,"5,00",out n,p.ui.Numbers),"Malformed cash");
            int[] decoded;
            Check(Decode(Encode(maximum),maximum.Length,out decoded) && Encode(decoded)==Encode(maximum),"Maximum values");
        }
    }
    internal static void CheckPanel(string output) {
        SetProcessDPIAware();Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string id="P3TrainerTest-"+Guid.NewGuid().ToString("N");
        string folder=Path.Combine(Path.GetTempPath(),id),name=@"Local\"+id;
        string file=Path.Combine(folder,"P3Trainer.ini"), fake=Path.Combine(folder,@"Win32\P3Trainer.asi");
        Directory.CreateDirectory(Path.GetDirectoryName(fake));
        try {
            Check(PanelText.Resolve("",CultureInfo.GetCultureInfo("de-AT"))==2,"German UI");
            Check(PanelText.Resolve("",CultureInfo.GetCultureInfo("zh-CN"))==0,"Chinese UI");
            Check(PanelText.Resolve("?",CultureInfo.GetCultureInfo("fr-FR"))==1,"Fallback");
            File.WriteAllText(file,"[SinglePlayer]\r\nEnabledV20=2097135\r\nValuesV20="+Encode(defaults)+"\r\n",Encoding.ASCII);
            using(var p=new FleetPanel(folder,name,1))Check(p.line==p.ui.Missing,"Missing plugin");
            File.WriteAllBytes(fake,new byte[0]);
            foreach(float scale in new[]{1f,0.8f,1.5f}) {
                using(var p=new FleetPanel(folder,name,scale)) {
                    Check(!p.damaged && p.mask==All-16 && !p.dirty,"Install defaults");
                    foreach(int index in new[]{1,2,0}) {
                        p.SelectLanguage(index);
                        Check(p.line==p.ui.Waiting && p.hint==p.ui.EditHelp,"Waiting");
                        p.Snapshot(output,scale==1?"":"-"+scale.ToString(Inv));
                        if(scale==1)p.CheckStatus(output);
                    }
                    Console.WriteLine("PASS: all three languages at scale {0}.",scale);
                }
            }
            CheckDrafts(folder,name);
            File.WriteAllText(file,"[SinglePlayer]\r\nEnabledV19=129007\r\nValuesV19=2000000,100,100,100,100,10,500,1,1000\r\n",Encoding.ASCII);
            using(var p=new FleetPanel(folder,name,1)) {
                Check(p.mask==(129007|New20) && p.saved[Cash]==2000000 && p.saved[Sight]==100,"Legacy migration");
                p.SelectLanguage(2);p.SelectLanguage(1);
                Check(p.ReadValues()=="" && p.ReadValues(ConfigKey)=="","Legacy configuration preserved");
            }
            File.WriteAllText(file,"[SinglePlayer]\r\nValuesV20=bad\r\n",Encoding.ASCII);
            using(var p=new FleetPanel(folder,name,1)) {
                p.SelectLanguage(2);Check(p.damaged && p.hint==p.ui.BadConfig,"Damaged configuration");
            }
            Console.WriteLine("PASS: detection, status, drafts, validation, settings, restart, old and invalid INI.");
        } finally {
            File.Delete(fake);File.Delete(file);
            Directory.Delete(Path.GetDirectoryName(fake));Directory.Delete(folder);
        }
    }
}
