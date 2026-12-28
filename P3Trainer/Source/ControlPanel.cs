using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Patrician III Single-player Trainer")]
[assembly: System.Reflection.AssemblyVersion("2.1.0.0")]

sealed partial class FleetPanel : Form {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern uint GetPrivateProfileInt(string section, string key, int def, string file);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern uint GetPrivateProfileString(string section,string key,string def,
                                               StringBuilder buffer,int size,string file);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool WritePrivateProfileString(string section, string key, string value, string file);
    readonly string ini,plugin,statusName;
    const int ReloadBit=1024, SightBit=2048, BuildBit=4096, StorageBit=8192, RepBit=16384, CrewBit=32768, VoteBit=65536,
              MoraleBit=131072, GuardBit=262144, CoastBit=524288, TowerBit=1048576,
              New19=BuildBit|StorageBit|RepBit|CrewBit|VoteBit, New20=MoraleBit|GuardBit|CoastBit|TowerBit, All=2097151;
    const string ConfigKey="EnabledV20", ValueKey="ValuesV20", Section="SinglePlayer";
    const int AllRows=-1, Cash=0, Production=5, Reload=6, Sight=7, Store=8, Defense=9;
    const int RowCount=21, LeftRows=10, ColumnWidth=531, Gap=18, RightX=ColumnWidth+2*Gap,
              PanelWidth=RightX+ColumnWidth+Gap, RightEdge=PanelWidth-Gap, TopRow=123, RowHeight=41;
    const int Footer=TopRow+(RowCount-LeftRows)*RowHeight, PanelHeight=Footer+109;
    const string VersionLabel="2.1", PanelSection="Panel", LanguageKey="Language";
    PanelText ui;
    readonly RadioButton[] languages=new RadioButton[PanelText.Codes.Length];
    readonly Button disableAll,enableAll,reset,apply;
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static readonly int[] defaults={5000000,100,100,50,200,10,100,200,1000,100,100,100,100,100};
    static readonly int[] maximum={999999999,1000,1000,1000,9999,100,1000,10000,3000,1000,1000,1000,1000,1000};
    static readonly int[] owners={0,6,7,7,12,15,8,9,10,18,19,19,20,20};
    readonly int[] bits={1,RepBit,2,CrewBit,MoraleBit,4,8,64,ReloadBit,SightBit,
        StorageBit,16,32,512,BuildBit,256,128,VoteBit,GuardBit,CoastBit,TowerBit};
    readonly Feature[] features=new Feature[RowCount];
    readonly Editor[] editors=new Editor[defaults.Length];
    int[] saved=(int[])defaults.Clone();
    bool ready,dirty,damaged;
    string hint="",result="";
    bool invalid;
    readonly Timer tick=new Timer();
    int mask;
    int lastGeneration, lastUpdate;
    bool haveSample, advancing;
    float z;
    string line="", info="", storage="", fleet="";
    bool overCapacity;
    Color signal;
    static readonly Color ink=Color.FromArgb(18,43,56), sea=Color.FromArgb(0,115,110),
        light=Color.FromArgb(240,245,245), grey=Color.FromArgb(77,98,111), gold=Color.FromArgb(239,192,113),
        warning=Color.FromArgb(170,60,25);
    static Font Face(float h,bool emphasis,bool chinese=false) {
        return new Font(chinese?"Microsoft YaHei UI":"Segoe UI",h,emphasis?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }
    static void LabelAt(Graphics g,string s,int x,int y,int w,int h,float fs,Color col,bool bold,bool right=false) {
        if(String.IsNullOrEmpty(s))return;
        using(SolidBrush brush=new SolidBrush(col))
        using(StringFormat f=new StringFormat()){
            f.LineAlignment=StringAlignment.Center;
            f.Alignment=right ? StringAlignment.Far : StringAlignment.Near;
            f.FormatFlags=StringFormatFlags.NoWrap;
            f.Trimming=StringTrimming.EllipsisCharacter;
            // Allow for longer translations and large live counters on narrow screens.
            while(true)using(Font font=Face(fs,bold,s[0]>='\u3000')) {
                float measured=g.MeasureString(s,font,Int32.MaxValue,f).Width;
                if(measured<=w || fs<=11) {
                    g.DrawString(s,font,brush,new RectangleF(x,y,w,h),f);
                    break;
                }
                fs=Math.Max(11,fs*w/measured-0.25f);
            }
        }
    }
    static void Sail(Graphics g,int x,int y) {
        var save=g.Save();
        g.TranslateTransform(x,y);
        using(SolidBrush b=new SolidBrush(gold))
        using(Pen p=new Pen(gold,1.6f)){
            g.FillPolygon(b,new[]{new Point(0,35),new Point(50,35),new Point(40,44),new Point(9,44)});
            g.FillPolygon(b,new[]{new Point(25,5),new Point(25,31),new Point(4,31)});
            g.DrawLine(p,29,0,29,35);
            g.DrawBezier(p,30,5,43,13,44,23,47,31);
            g.DrawLine(p,30,31,47,31);
            g.DrawLine(p,29,0,39,3);
            g.DrawBezier(p,2,49,20,43,30,55,49,48);
        }
        g.Restore(save);
    }
    sealed class Toggle:CheckBox {
        readonly FleetPanel host;
        bool over;
        public Toggle(FleetPanel f,int id) {
            host=f;AutoSize=false;AutoCheck=false;Cursor=Cursors.Hand;
            AccessibleRole=AccessibleRole.CheckButton;
            SetBounds(f.Px(ColumnWidth-65),0,f.Px(60),f.Px(RowHeight-1));
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            Click+=delegate{host.Change(host.mask^host.bits[id],id);};
            MouseEnter+=delegate{over=true;Invalidate();};
            MouseLeave+=delegate{over=false;Invalidate();};
        }
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;
            g.Clear(Color.White);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(host.z,host.z);
            g.TranslateTransform(2,(RowHeight-1)/2-27);
            using(SolidBrush rail=new SolidBrush(Checked?(over?Color.FromArgb(0,142,131):sea):(over?grey:Color.FromArgb(156,171,179)))){
                g.FillEllipse(rail,10,15,24,24);g.FillRectangle(rail,22,15,21,24);
                g.FillEllipse(rail,31,15,24,24);
            }
            g.FillEllipse(Brushes.White,Checked?34:13,18,18,18);
            if(Focused && ShowFocusCues) {
                using(Pen pen=new Pen(sea,1)){pen.DashStyle=DashStyle.Dot;g.DrawRectangle(pen,4,9,56,35);}
            }
        }
    }
    sealed class Editor:Panel {
        public readonly TextBox input=new TextBox();
        readonly FleetPanel host;
        public readonly int index;
        public Editor(FleetPanel f,int i,int x,int width) {
            host=f;index=i;
            DoubleBuffered=true;BackColor=Color.White;Cursor=Cursors.IBeam;
            SetBounds(f.Px(x),f.Px((RowHeight-33)/2),f.Px(width),f.Px(33));
            input.BorderStyle=BorderStyle.None;
            input.Font=Face(15*f.z,true);
            input.TextAlign=HorizontalAlignment.Center;
            input.ForeColor=ink;input.BackColor=Color.FromArgb(241,247,247);
            input.SetBounds(f.Px(4),(Height-input.PreferredHeight)/2,Width-f.Px(8),input.PreferredHeight);
            input.ImeMode=ImeMode.Disable;
            Controls.Add(input);
            Click+=delegate{input.Focus();input.SelectAll();};
            bool selectOnClick=false;
            input.Enter+=delegate{
                selectOnClick=Control.MouseButtons==MouseButtons.Left;
                host.result="";
                int n;
                if(i==Cash && TryValue(out n))input.Text=n.ToString(Inv);
                input.SelectAll();host.UpdateHint();Invalidate();
            };
            input.MouseUp+=delegate{
                if(selectOnClick && input.SelectionLength==0)input.SelectAll();
                selectOnClick=false;
            };
            input.Leave+=delegate{
                selectOnClick=false;
                int n;
                if(TryValue(out n))Display(n);
                host.UpdateHint();Invalidate();
            };
            input.TextChanged+=delegate{host.result="";host.UpdateHint();Invalidate();};
            input.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;host.ApplyValues(AllRows);}
                if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Display(host.saved[i]);input.SelectAll();}
            };
            Display(f.saved[i]);
        }
        public void Display(int n) {
            input.Text=index==Cash && !input.Focused?n.ToString("N0",host.ui.Numbers):FormatValue(index,n,host.ui.Numbers);
        }
        public bool TryValue(out int n) {
            return Parse(index,input.Text,out n,host.ui.Numbers);
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            int n;bool ok=TryValue(out n);
            Color c=!ok?warning:input.Focused?sea:n!=host.saved[index]?Color.FromArgb(188,126,28):Color.FromArgb(153,182,186);
            using(var pen=new Pen(c,input.Focused?2:1.2f))
            using(var brush=new SolidBrush(input.BackColor))
            using(var border=new GraphicsPath()){
                float d=host.Px(10),w=Width-3,h=Height-3;
                border.AddArc(1,1,d,d,180,90);border.AddArc(1+w-d,1,d,d,270,90);
                border.AddArc(1+w-d,1+h-d,d,d,0,90);border.AddArc(1,1+h-d,d,d,90,90);
                border.CloseFigure();
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                e.Graphics.FillPath(brush,border);
                e.Graphics.DrawPath(pen,border);
            }
        }
    }
    sealed class Feature:Panel {
        readonly FleetPanel host;
        readonly int id;
        readonly bool pair;
        public readonly Toggle toggle;
        public Feature(FleetPanel f,int row) {
            host=f;id=row;DoubleBuffered=true;BackColor=Color.White;
            int col=id<LeftRows?0:1, pos=id<LeftRows?id:id-LeftRows;
            SetBounds(f.Px(col==0?Gap:RightX),f.Px(TopRow+RowHeight*pos),f.Px(ColumnWidth),f.Px(RowHeight-1));
            TabIndex=id;
            int first=Array.IndexOf(owners,id);
            pair=first!=Array.LastIndexOf(owners,id);
            for(int i=0;i<owners.Length;i++)if(owners[i]==id){
                int width=i==Cash?144:pair?56:i==Store?80:74;
                Editor edit=f.editors[i]=new Editor(f,i,(pair && i==first?267:i==Cash?414:430)-width,width);
                Controls.Add(edit);
            }
            toggle=new Toggle(f,id);
            Controls.Add(toggle);
            toggle.CheckedChanged+=delegate{Invalidate();};
            toggle.Checked=(f.mask&f.bits[id])!=0;
            // Leave space around the fields for selecting text without toggling a lock.
            int hitWidth=f.Px(pair?134:first<0?211:188);
            MouseMove+=delegate(object sender,MouseEventArgs e){Cursor=e.X<hitWidth?Cursors.Hand:Cursors.Default;};
            MouseClick+=delegate(object sender,MouseEventArgs e){
                if(e.Button==MouseButtons.Left && e.X<hitWidth)host.Change(host.mask^host.bits[id],id);
            };
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            Graphics g=e.Graphics;g.ScaleTransform(host.z,host.z);
            int h=RowHeight-1;
            int index=Array.LastIndexOf(owners,id);
            PanelText t=host.ui;
            if(index>=Defense) {
                LabelAt(g,t.Names[id],15,0,121,22,15,sea,true);
                LabelAt(g,t.Mayor,15,20,121,17,11,grey,false);
            } else LabelAt(g,t.Names[id],15,0,pair?120:index<0?198:173,h,15,ink,true);
            if(index<0) {
                LabelAt(g,t.Descriptions[id],215,0,243,h,14,toggle.Checked?sea:grey,false,true);
                return;
            }
            if(pair) {
                LabelAt(g,index>=Defense?t.RangeBonus:t.Acceleration,136,0,70,h,14,grey,false,true);
                LabelAt(g,"%",268,0,20,h,14,grey,false);
                LabelAt(g,t.Descriptions[id],289,0,80,h,14,grey,false,true);
            } else if(id!=0)LabelAt(g,t.Descriptions[id],189,0,index==Store?156:162,h,14,grey,false,true);
            LabelAt(g,t.Units[index],id==0?416:432,0,id==0?49:34,h,14,grey,false);
        }
    }
    int Px(int n) {return (int)Math.Round(z*n);}
    Button MakeButton(int x,int y,int w,bool primary) {
        Button b=new Button();
        b.SetBounds(Px(x),Px(y),Px(w),Px(39));b.Cursor=Cursors.Hand;
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.BackColor=primary?sea:Color.FromArgb(222,231,233);
        b.ForeColor=primary?Color.White:ink;b.Font=Face(14*z,true);
        return b;
    }
    Button AddAction(int x,int w,bool primary,Action action) {
        Button b=MakeButton(x,Footer+42,w,primary);
        b.Click+=delegate{action();};
        Controls.Add(b);return b;
    }
    // Use our own buttons so a German or English session does not show
    // Windows' native-language Yes/No/Cancel captions.
    DialogResult Prompt(string title,string message,bool ask) {
        using(var dialog=new Form()) {
            dialog.Text=title;dialog.AutoScaleMode=AutoScaleMode.None;
            dialog.FormBorderStyle=FormBorderStyle.FixedDialog;
            dialog.StartPosition=FormStartPosition.CenterParent;
            dialog.MaximizeBox=dialog.MinimizeBox=dialog.ShowInTaskbar=false;
            dialog.ClientSize=new Size(Px(474),Px(158));
            dialog.BackColor=light;dialog.ForeColor=ink;
            Label body=new Label();
            body.SetBounds(Px(20),Px(12),Px(434),Px(76));
            body.Text=message;body.Font=Face(15*z,false,ui.Index==0);
            body.TextAlign=ContentAlignment.MiddleLeft;dialog.Controls.Add(body);
            Button accept=MakeButton(ask?20:316,99,138,true);
            accept.Text=ask?ui.Apply:ui.OK;accept.DialogResult=ask?DialogResult.Yes:DialogResult.OK;
            dialog.Controls.Add(accept);dialog.AcceptButton=accept;
            if(ask) {
                Button discard=MakeButton(168,99,138,false), cancel=MakeButton(316,99,138,false);
                discard.Text=ui.Discard;discard.DialogResult=DialogResult.No;
                cancel.Text=ui.Cancel;cancel.DialogResult=DialogResult.Cancel;
                dialog.Controls.Add(discard);dialog.Controls.Add(cancel);dialog.CancelButton=cancel;
            } else dialog.CancelButton=accept;
            return dialog.ShowDialog(this);
        }
    }
    void AddLanguage(int index) {
        var b=languages[index]=new RadioButton();
        b.Appearance=Appearance.Button;b.AutoSize=false;b.FlatStyle=FlatStyle.Flat;
        b.SetBounds(Px(RightEdge-268+index*90),Px(89),Px(88),Px(28));
        b.FlatAppearance.BorderSize=0;
        b.FlatAppearance.CheckedBackColor=sea;b.BackColor=Color.FromArgb(222,231,233);
        b.TextAlign=ContentAlignment.MiddleCenter;b.Font=Face(13*z,true,index==0);b.Cursor=Cursors.Hand;
        b.Text=PanelText.Languages[index];b.Checked=index==ui.Index;
        b.CheckedChanged+=delegate{if(b.Checked && ready)ChangeLanguage(index);};
        Controls.Add(b);
    }
    void Localize() {
        Text=ui.Game+"  ·  "+ui.Trainer+"  "+VersionLabel;
        disableAll.Text=ui.DisableAll;enableAll.Text=ui.EnableAll;reset.Text=ui.Reset;apply.Text=ui.Apply;
        foreach(var b in languages) {
            b.ForeColor=b.Checked?Color.White:ink;
            b.FlatAppearance.MouseOverBackColor=b.Checked?sea:Color.FromArgb(206,224,226);
            b.AccessibleName=ui.Language+" · "+b.Text;
        }
        for(int i=0;i<features.Length;i++) {
            Toggle t=features[i].toggle;
            t.AccessibleName=ui.Format(ui.Toggle,ui.Names[i]);
            t.AccessibleDescription=i>=owners[Defense]?ui.Mayor:ui.Descriptions[i];
        }
        for(int i=0;i<editors.Length;i++) {
            TextBox box=editors[i].input;
            box.AccessibleName=ui.Format(ui.EditorName,ui.Fields[i],ui.Units[i]);
            box.AccessibleDescription=Range(i)+"  "+ui.Notes[i];
        }
        ready=true;UpdateHint();ReadStatus();Invalidate(true);
    }
    void ChangeLanguage(int index) {
        // Reformat only valid drafts. Never apply values or touch switches here.
        var old=ui;
        ready=false;ui=new PanelText(index);result="";
        foreach(int i in new[]{Cash,Sight}) {
            int n;
            if(Parse(i,editors[i].input.Text,out n,old.Numbers))editors[i].Display(n);
        }
        Localize();
        string code=PanelText.Codes[index];
        if(!WritePrivateProfileString(PanelSection,LanguageKey,code,ini) || ReadValues(LanguageKey,PanelSection)!=code)
            Prompt(ui.WriteFailed,ui.LanguageHelp,false);
    }
    FleetPanel() : this(Application.StartupPath,@"Local\P3Trainer_33570_Status_v1",0) {}
    FleetPanel(string folder,string statusName,float scale) {
        this.statusName=statusName;
        ini=Path.Combine(folder,"P3Trainer.ini");
        plugin=Path.Combine(folder,@"Win32\P3Trainer.asi");
        ui=new PanelText(PanelText.Resolve(ReadValues(LanguageKey,PanelSection),CultureInfo.CurrentUICulture));
        AutoScaleMode=AutoScaleMode.None;
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        using(Graphics g=CreateGraphics())z=scale>0?scale:Math.Min(g.DpiX/96f,Math.Min((area.Width-24)/(float)PanelWidth,(area.Height-50)/(float)PanelHeight));
        ClientSize=new Size(Px(PanelWidth),Px(PanelHeight));
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        DoubleBuffered=true;BackColor=light;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        int previous=(int)GetPrivateProfileInt(Section,"EnabledV12",127,ini)&127;
        previous=(int)GetPrivateProfileInt(Section,"EnabledV13",previous|128,ini)&255;
        previous=(int)GetPrivateProfileInt(Section,"EnabledV14",previous|768,ini)&1023;
        previous=(int)GetPrivateProfileInt(Section,"EnabledV17",previous|ReloadBit,ini)&2047;
        previous=(int)GetPrivateProfileInt(Section,"EnabledV18",previous|SightBit,ini)&4095;
        previous=(int)GetPrivateProfileInt(Section,"EnabledV19",previous|New19,ini)&131071;
        mask=(int)GetPrivateProfileInt(Section,ConfigKey,previous|New20,ini)&All;
        int[] current;
        string raw=ReadValues();
        int count=defaults.Length;
        if(raw.Length==0){raw=ReadValues("ValuesV19");count=Defense;}
        if(raw.Length==0){raw=ReadValues("ValuesV18");count=Store;}
        if(raw.Length==0){raw=ReadValues("ValuesV17");count=Sight;}
        if(raw.Length==0){raw=ReadValues("ValuesV16");count=Reload;}
        if(Decode(raw,count,out current))saved=current;
        else damaged=true;
        for(int i=0;i<features.Length;i++)Controls.Add(features[i]=new Feature(this,i));
        for(int i=0;i<languages.Length;i++)AddLanguage(i);
        disableAll=AddAction(Gap,106,false,delegate{Change(0,AllRows);});
        enableAll=AddAction(132,106,false,delegate{Change(All,AllRows);});
        reset=AddAction(RightEdge-278,136,false,delegate{
            for(int i=0;i<editors.Length;i++)editors[i].Display(defaults[i]);
            result=dirty?ui.DefaultsReady:ui.AlreadyDefault;UpdateHint();
        });
        apply=AddAction(RightEdge-134,134,true,delegate{ApplyValues(AllRows);});
        tick.Interval=550;
        tick.Tick+=delegate{ReadStatus();};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(!dirty || e.CloseReason!=CloseReason.UserClosing)return;
            DialogResult answer=Prompt(ui.Unsaved,ui.CloseQuestion,true);
            e.Cancel=answer==DialogResult.Cancel || (answer==DialogResult.Yes && !ApplyValues(AllRows));
        };
        Disposed+=delegate{tick.Dispose();};
        ActiveControl=features[0].toggle;
        Localize();tick.Start();
    }
    string Range(int i) {
        string min=i==Production || i==Store || i==Sight?"1":"0";
        string max=i==Sight?FormatValue(i,maximum[i],ui.Numbers):maximum[i].ToString("N0",ui.Numbers);
        return min+"–"+max+" "+ui.Units[i];
    }
    static string FormatValue(int i,int n,CultureInfo numbers=null) {
        return i==Sight?(n/100m).ToString("0.##",numbers??Inv):n.ToString(Inv);
    }
    // A null culture means the plugin's invariant, comma-delimited file format.
    static bool Parse(int i,string s,out int n,CultureInfo numbers=null) {
        bool editing=numbers!=null;
        n=0;
        if(editing)s=s.Trim().Replace('，',',');
        if(i==Sight) {
            if(editing)s=s.Replace('。','.').Replace('．','.').Replace(',','.');
            int point=s.IndexOf('.');
            if(point<0)point=s.Length;
            else if(s.Length-point<2 || s.Length-point>3)return false;
            if(point<1 || point>9)return false;
            for(int j=0;j<s.Length;j++)if(j!=point && (s[j]<'0' || s[j]>'9'))return false;
            decimal factor;
            if(!decimal.TryParse(s,NumberStyles.AllowDecimalPoint,Inv,out factor) ||
               factor<1 || factor*100>maximum[i])return false;
            n=(int)(factor*100);
            return true;
        }
        string digits=editing && i==Cash?s.Replace(numbers.NumberFormat.NumberGroupSeparator,""):s;
        if(digits.Length==0 || digits.Length>9)return false;
        foreach(char c in digits)if(c<'0' || c>'9')return false;
        if(!int.TryParse(digits,NumberStyles.None,Inv,out n) || n>maximum[i] || ((i==Production || i==Store) && n==0))return false;
        return digits==s || s==n.ToString("N0",numbers);
    }
    static bool Decode(string raw,int count,out int[] v) {
        v=(int[])defaults.Clone();
        if(raw.Length==0)return true;
        var parts=raw.Split(',');
        if(raw.Length>=79 || parts.Length!=count)return false;
        for(int i=0;i<parts.Length;i++)if(!Parse(i,parts[i],out v[i]))return false;
        return true;
    }
    static string Encode(int[] v) {
        var parts=new string[v.Length];
        for(int i=0;i<v.Length;i++)parts[i]=FormatValue(i,v[i]);
        return String.Join(",",parts);
    }
    string ReadValues(string key=ValueKey,string section=Section) {
        var text=new StringBuilder(80);
        GetPrivateProfileString(section,key,"",text,text.Capacity,ini);
        return text.ToString();
    }
    void UpdateHint() {
        if(!ready)return;
        dirty=damaged;
        int error=-1,focus=-1;
        foreach(Editor edit in editors) {
            int i=edit.index,n;
            if(!edit.TryValue(out n) && error<0)error=i;
            if(edit.input.Focused)focus=i;
            if(n!=saved[i])dirty=true;
        }
        dirty|=error>=0;
        invalid=error>=0 || damaged;
        if(error==Sight)hint=ui.Format(ui.SightError,Range(Sight));
        else if(error>=0)hint=ui.Format(ui.IntegerError,ui.Fields[error],Range(error));
        else if(damaged)hint=ui.BadConfig;
        else if(result.Length>0)hint=result;
        else if(focus>=0)hint=ui.Fields[focus]+"   "+Range(focus)+"    "+ui.Notes[focus];
        else hint=dirty?ui.PendingHelp:ui.EditHelp;
        Invalidate(new Rectangle(0,Px(Footer+1),Width,Px(41)));
    }
    bool SaveError() {
        Prompt(ui.WriteFailed,ui.WriteHelp,false);
        return false;
    }
    bool ApplyValues(int row) {
        // Enabling one row commits only its own fields, never an unrelated draft.
        int[] next=(int[])saved.Clone();
        bool changed=damaged;
        for(int i=0;i<editors.Length;i++) {
            if(row!=AllRows && owners[i]!=row)continue;
            if(!editors[i].TryValue(out next[i])) {
                editors[i].input.Focus();editors[i].input.SelectAll();UpdateHint();
                return false;
            }
            changed|=next[i]!=saved[i];
        }
        if(!changed && row!=AllRows)return true;
        string encoded=Encode(next);
        if(!WritePrivateProfileString(Section,ValueKey,encoded,ini) || ReadValues()!=encoded)return SaveError();
        saved=next;damaged=false;
        foreach(Editor edit in editors) {
            if(row!=AllRows && owners[edit.index]!=row)continue;
            edit.Display(saved[edit.index]);edit.Invalidate();
        }
        result=row==AllRows?ui.Saved:"";
        UpdateHint();ReadStatus();return true;
    }
    void Change(int value,int row) {
        bool activating=(value&~mask)!=0;
        if(activating && (row==AllRows || Array.IndexOf(owners,row)>=0)) {
            if(damaged && row!=AllRows){UpdateHint();return;}
            if(!ApplyValues(row))return;
        }
        if(!WritePrivateProfileString(Section,ConfigKey,value.ToString(Inv),ini) ||
           GetPrivateProfileInt(Section,ConfigKey,-1,ini)!=(uint)value){
            SaveError();return;
        }
        mask=value;result="";
        for(int i=0;i<features.Length;i++)features[i].toggle.Checked=(value&bits[i])!=0;
        UpdateHint();ReadStatus();Invalidate();
    }
    void ReadStatus() {
        string top=ui.Waiting, detail=ui.StartHelp;
        string fleetText=ui.NoData;
        bool freeRent=(mask&512)!=0;
        string stock=(mask&16)!=0?(freeRent?ui.LockedFree:ui.LockedPaid):ui.Unlocked;
        bool extra=false;
        Color dot=gold;
        bool active=false;
        try {
            using(var mm=MemoryMappedFile.OpenExisting(statusName,MemoryMappedFileRights.Read))
            using(var view=mm.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read)) {
                int[] d=new int[65];
                view.ReadArray(0,d,0,19);
                if(d[0]!=0x50335431 || d[1]!=1) {
                    top=ui.Inactive;detail=d[1]==2?ui.Conflict:ui.InitFailed;
                } else if(d[17]!=11 || view.Capacity<260) {
                    top=ui.Restart;detail=ui.OldPlugin;
                } else if(d[2]==0) {
                    top=ui.Loaded;detail=ui.SoloOnly;
                } else {
                    // The last snapshot stays available when the game pauses or returns
                    // to the menu. Only a changing simulation counter proves it is live.
                    active=true;
                    int now=Environment.TickCount;
                    if(!haveSample || d[16]!=lastGeneration) {
                        advancing=haveSample;
                        lastGeneration=d[16];
                        lastUpdate=now;
                        haveSample=true;
                    } else if(unchecked((uint)(now-lastUpdate))>=2200u) {
                        advancing=false;
                    }
                    view.ReadArray(120,d,30,d.Length-30);
                    bool ok=d[3]==mask && d[38]==0;
                    for(int i=0;i<Store;i++)ok&=d[30+i]==saved[i];
                    ok&=d[48]==saved[Store];
                    for(int i=Defense;i<saved.Length;i++)ok&=d[58+i-Defense]==saved[i];
                    if(ok) {
                        string crew=d[4]>0?ui.Format(ui.Crew,d[50]+(d[51]>0?" / "+d[51]:"")):ui.NoShips;
                        fleetText=ui.Format(ui.Summary,crew,d[63],d[53]+d[54],d[55]);
                    }
                    top=!ok?ui.Syncing:!advancing?ui.LastData:mask==0?ui.Off:ui.Connected;
                    if(ok && advancing)dot=Color.FromArgb(106,222,183);
                    if(ok && d[5]>0 && d[18]>0) {
                        bool over=d[9]>d[18];
                        extra=over && !freeRent;
                        stock=ui.Format(advancing?ui.Warehouse:ui.LastWarehouse,d[9],d[18])
                            +(freeRent?ui.Free:extra?ui.Rent:"");
                    }
                    detail=ok?ui.Format(ui.Stats,d[4],d[5],d[6]):ui.SyncHelp;
                    if(d[38]!=0){top=ui.Invalid;detail=ui.InvalidHelp;}
                }
            }
        } catch(FileNotFoundException) {
            if(!File.Exists(plugin)) {
                top=ui.Missing;detail=ui.MissingHelp;
            }
        } catch(Exception) {top=ui.Unreadable;detail=ui.Permissions;}
        if(!active)haveSample=advancing=false;
        if(fleetText!=fleet){
            fleet=fleetText;
            Invalidate(new Rectangle(Px(18),Px(Footer-RowHeight),Px(ColumnWidth),Px(RowHeight)));
        }
        if(storage!=stock || extra!=overCapacity) {
            storage=stock;overCapacity=extra;
            Invalidate(new Rectangle(0,Px(Footer+40),Width,Px(55)));
        }
        if(line!=top || info!=detail || signal!=dot){
            line=top;info=detail;signal=dot;Invalidate(new Rectangle(0,0,Width,Px(120)));
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        Graphics g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.ScaleTransform(z,z);
        using(var b=new LinearGradientBrush(new Point(0,0),new Point(PanelWidth,83),ink,Color.FromArgb(14,74,82)))
            g.FillRectangle(b,0,0,PanelWidth,83);
        Sail(g,22,15);
        LabelAt(g,ui.Game,86,10,205,35,22,Color.White,true);
        LabelAt(g,ui.Trainer+"   /   STEAM  "+VersionLabel,87,43,214,26,12,gold,true);
        using(var p=new Pen(Color.FromArgb(65,178,221,217)))g.DrawLine(p,310,17,310,66);
        using(var b=new SolidBrush(signal))g.FillEllipse(b,335,24,9,9);
        LabelAt(g,line,352,10,540,35,16,Color.White,true);
        LabelAt(g,info,332,40,597,31,14,Color.FromArgb(211,232,231),false);
        int count=0;foreach(Feature row in features)if(row.toggle.Checked)count++;
        LabelAt(g,ui.Format(ui.Enabled,count,features.Length),RightEdge-166,14,157,32,15,Color.White,true,true);
        using(var b=new SolidBrush(Color.FromArgb(57,113,116)))g.FillRectangle(b,RightEdge-140,53,128,5);
        using(var b=new SolidBrush(gold))g.FillRectangle(b,RightEdge-140,53,128*count/features.Length,5);
        LabelAt(g,ui.Players,Gap,83,ColumnWidth,40,16,ink,true);
        LabelAt(g,ui.Towns,RightX,83,250,40,16,ink,true);
        using(var brush=new SolidBrush(Color.FromArgb(222,237,236)))
            g.FillRectangle(brush,18,Footer-RowHeight,ColumnWidth,RowHeight-1);
        LabelAt(g,fleet,33,Footer-RowHeight,ColumnWidth-28,RowHeight,14,sea,true);
        LabelAt(g,hint,Gap,Footer,RightEdge-122,40,14,invalid?warning:result.Length>0?sea:grey,false);
        if(dirty)LabelAt(g,ui.Pending,RightEdge-100,Footer,100,40,14,warning,true,true);
        LabelAt(g,storage,252,Footer+40,RightEdge-542,42,14,overCapacity?warning:sea,true);
        LabelAt(g,ui.Warning,Gap,Footer+83,RightEdge-Gap,25,12,grey,false);
    }
    [STAThread]
    static void Main() {
        SetProcessDPIAware();Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new FleetPanel());
    }
}
