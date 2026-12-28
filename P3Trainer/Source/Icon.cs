using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class FleetIcon {
    static void Main(string[] args) {
        int[] sizes={16,24,32,48,64,128,256};
        using(var f=new BinaryWriter(File.Create(args[0]))) {
            f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
            int start=6+sizes.Length*16;
            foreach(int n in sizes) {
                using(var bitmap=new Bitmap(n,n))
                using(var g=Graphics.FromImage(bitmap))
                using(var gold=new SolidBrush(Color.FromArgb(246,194,98)))
                using(var teal=new SolidBrush(Color.FromArgb(15,59,74)))
                using(var edge=new Pen(Color.FromArgb(246,194,98),2.5f))
                using(var temp=new MemoryStream()){
                    g.ScaleTransform(n/64f,n/64f);g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.FillEllipse(teal,1,1,62,62);
                    g.FillPolygon(gold,new[]{new Point(10,39),new Point(55,39),new Point(45,48),new Point(18,48)});
                    g.FillPolygon(Brushes.White,new[]{new Point(30,9),new Point(30,35),new Point(13,35)});
                    g.FillPolygon(gold,new[]{new Point(34,13),new Point(34,35),new Point(51,35)});
                    g.DrawBezier(edge,17,53,27,49,37,57,46,52);
                    bitmap.Save(temp,ImageFormat.Png);
                    f.Write((byte)n);f.Write((byte)n);f.Write((short)0);
                    f.Write((short)1);f.Write((short)32);f.Write((int)temp.Length);f.Write(start);
                    long cursor=f.BaseStream.Position;
                    f.BaseStream.Position=start;f.Write(temp.ToArray());start+=(int)temp.Length;
                    f.BaseStream.Position=cursor;
                }
            }
        }
    }
}
