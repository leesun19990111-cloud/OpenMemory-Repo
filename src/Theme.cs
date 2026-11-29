using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace OpenMemory {
 public static class Brand {
  public static readonly Color Surface=Color.FromArgb(247,247,250), Ink=Color.FromArgb(25,27,33), Blue=Color.FromArgb(0,111,255), Muted=Color.FromArgb(103,109,122), Line=Color.FromArgb(207,211,221), Info=Color.FromArgb(233,235,242);
  static Image logo;
  public static Image Logo {get {if(logo==null){using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("OpenMemory.Brand.png")){if(stream!=null)using(var source=Image.FromStream(stream))logo=new Bitmap(source);}}return logo;}}
  public static GraphicsPath Shape(RectangleF rect,float radius){var p=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(rect.Width,rect.Height));p.AddArc(rect.X,rect.Y,d,d,180,90);p.AddArc(rect.Right-d,rect.Y,d,d,270,90);p.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);p.AddArc(rect.X,rect.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
 }
 public class RoundedButton : Button {
  public bool Primary;bool hover;
  public RoundedButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;}
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnPaint(PaintEventArgs e){
   e.Graphics.Clear(Parent==null?Brand.Surface:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   var rect=new RectangleF(1,1,Width-3,Height-3);
   var fill=!Enabled?Color.FromArgb(236,237,241):Primary?(hover?Color.FromArgb(0,94,228):Brand.Blue):(hover?Color.FromArgb(242,245,252):Color.White);
   using(var path=Brand.Shape(rect,9))using(var brush=new SolidBrush(fill))using(var pen=new Pen(Primary && Enabled?Brand.Blue:Brand.Line)){e.Graphics.FillPath(brush,path);e.Graphics.DrawPath(pen,path);}
   TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,!Enabled?Color.FromArgb(153,159,169):Primary?Color.White:Brand.Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
   if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-6,-6));
  }
 }
 public class RoundedPanel : Panel {
  public Color Fill=Color.White;public bool DrawBorder;
  public RoundedPanel(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);Padding=new Padding(12);}
  protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(Parent==null?Brand.Surface:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var path=Brand.Shape(new RectangleF(1,1,Width-3,Height-3),10))using(var brush=new SolidBrush(Fill)){e.Graphics.FillPath(brush,path);if(DrawBorder)using(var pen=new Pen(Brand.Line))e.Graphics.DrawPath(pen,path);}}
 }
}
