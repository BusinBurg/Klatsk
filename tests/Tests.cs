using System; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Reflection; using System.Windows.Forms; using Screenshoter;
static class T {
 static int bad; static void Ck(string n,bool ok){ if(!ok)bad++; Console.WriteLine((ok?"ok   ":"FAIL ")+n);}
 static void M(Control c,string n,int x,int y,int clicks){ typeof(OverlayForm).GetMethod(n,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(c,new object[]{new MouseEventArgs(MouseButtons.Left,clicks,x,y,0)}); }
 static void M(Control c,string n,int x,int y){M(c,n,x,y,1);}
 static void Drag(OverlayForm f,int a,int b,int c,int d){M(f,"OnMouseDown",a,b);M(f,"OnMouseMove",c,d);M(f,"OnMouseUp",c,d);}
 static void Dbl(OverlayForm f,int x,int y){M(f,"OnMouseDown",x,y,1);M(f,"OnMouseUp",x,y,1);M(f,"OnMouseDown",x,y,2);M(f,"OnMouseUp",x,y,2);}
 static void Pump(int ms){ var sw=System.Diagnostics.Stopwatch.StartNew(); while(sw.ElapsedMilliseconds<ms){Application.DoEvents();System.Threading.Thread.Sleep(5);} }
 static void Snap(Control f,string p){ Application.DoEvents(); using(Bitmap b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(0,0,f.Width,f.Height));b.Save(p);} }
 static void Screen(Form f,string p){ f.TopMost=true; Pump(400); using(Bitmap b=new Bitmap(f.Width,f.Height)){using(Graphics q=Graphics.FromImage(b))q.CopyFromScreen(f.Location,Point.Empty,f.Size);b.Save(p);} }
 static Bitmap Bg(){ Bitmap b=new Bitmap(1600,900,PixelFormat.Format32bppPArgb); using(Graphics g=Graphics.FromImage(b)){ g.Clear(Color.White); for(int x=0;x<1600;x+=100)for(int y=0;y<900;y+=100)using(SolidBrush s=new SolidBrush(Color.FromArgb(x/7,y/4,150)))g.FillRectangle(s,x,y,90,90);} return b;}
 static WinInfo A=new WinInfo((IntPtr)1,new Rectangle(100,100,500,300),"Окно А — Блокнот"), B=new WinInfo((IntPtr)2,new Rectangle(300,200,700,500),"Окно Б");
 static OverlayForm New(Settings s,StartMode m,Bitmap bg){ Rectangle v=new Rectangle(-9000,0,1600,900); OverlayForm f=new OverlayForm(bg,v,new Rectangle[]{new Rectangle(-9000,0,800,900),new Rectangle(-8200,0,800,900)},new WinInfo[]{A,B},(IntPtr)2,s,m); f.Show(); Application.DoEvents(); return f;}
 static void K(OverlayForm f,Keys k){f.HandleKey(k);Application.DoEvents();}
 static int Diff(Bitmap a,Bitmap b){int n=0;for(int x=0;x<a.Width;x+=2)for(int y=0;y<a.Height;y+=2)if(a.GetPixel(x,y).ToArgb()!=b.GetPixel(x,y).ToArgb())n++;return n;}
 [STAThread] static int Main(string[] a){ Application.EnableVisualStyles(); string o=a[0]; Directory.CreateDirectory(o); Anim.Enabled=false;
  Ck("all translations complete: "+string.Join(",",L.Missing().ToArray()),L.Missing().Count==0);
  { Settings ls=Settings.Load(Path.Combine(o,"l.ini")); ls.Language="de"; ls.Save(); Ck("language saved",Settings.Load(Path.Combine(o,"l.ini")).Language=="de"); }
  foreach(string lc in new string[]{"zh","ar","hi","bn","ja","de","en"}){ L.Set(lc); Settings ls=Settings.Load(Path.Combine(o,"l.ini")); Ck("lang "+lc+" active",L.Codes[L.Current]==lc);
    SettingsForm lf=new SettingsForm(ls,delegate{return null;},Icon.ExtractAssociatedIcon(typeof(T).Assembly.Location)); lf.Show(); Screen(lf,o+"/lang_"+lc+"_0.png"); lf.ShowPage(3); Screen(lf,o+"/lang_"+lc+"_3.png"); lf.Close();
    OverlayForm lo=New(ls,StartMode.Area,Bg()); M(lo,"OnMouseMove",150,150); Snap(lo,o+"/lang_"+lc+"_hover.png"); Drag(lo,100,100,700,500); Snap(lo,o+"/lang_"+lc+"_bar.png"); lo.Close(); }
  L.Set("ru");
  Settings s=Settings.Load(Path.Combine(o,"s.ini")); s.Folder=Path.Combine(o,"shots"); s.AreaKey=Keys.Control|Keys.F9; s.WindowKey=Keys.Control|Keys.F10; s.Save();
  Settings s2=Settings.Load(Path.Combine(o,"s.ini")); Ck("settings roundtrip",s2.Folder==s.Folder&&s2.AreaKey==s.AreaKey&&s2.WindowKey==s.WindowKey&&s2.Notify&&s2.Animations);
  Bitmap src=Bg();
  // окна
  OverlayForm f=New(s,StartMode.Area,Bg());
  M(f,"OnMouseMove",150,150); Ck("hover top window",f.Hover==A.Bounds); M(f,"OnMouseMove",650,450); Ck("hover second window",f.Hover==B.Bounds);
  M(f,"OnMouseMove",1500,800); Ck("hover nothing",f.Hover.IsEmpty); M(f,"OnMouseMove",150,150); Snap(f,o+"/hover.png");
  Dbl(f,150,150); Ck("double click selects window",f.Selection==A.Bounds); Ck("hover hidden after select",f.Hover.IsEmpty); Snap(f,o+"/window.png");
  Dbl(f,200,200); Ck("double click inside selection = copy/close (not reselect)",f.IsDisposed||f.Selection==A.Bounds);
  f=New(s,StartMode.Area,Bg()); Drag(f,50,50,80,80); Dbl(f,650,450); Ck("double click outside selection selects window",f.Selection==B.Bounds); f.Close();
  f=New(s,StartMode.Full,Bg()); Dbl(f,650,450); Ck("double click inside full screen selects window",f.Selection==B.Bounds); f.Close();
  f=New(s,StartMode.Window,Bg()); Ck("start in window mode = foreground",f.Selection==B.Bounds); f.Close();
  f=New(s,StartMode.Area,Bg()); System.Windows.Forms.Cursor.Position=new Point(-9000+150,150); K(f,Keys.W); Ck("W selects window",!f.Selection.IsEmpty); f.Close();
  // старое поведение
  f=New(s,StartMode.Area,Bg()); Ck("client size",f.ClientSize==new Size(1600,900)); Snap(f,o+"/start.png");
  Drag(f,150,120,600,400); Ck("select",f.Selection==new Rectangle(150,120,451,281));
  Drag(f,300,300,320,330); Ck("move",f.Selection==new Rectangle(170,150,451,281));
  Drag(f,170,150,100,100); Ck("resize",f.Selection.Location==new Point(100,100)&&f.Selection.Right==621);
  f.Do(Act.Full); Ck("full monitor",f.Selection==new Rectangle(0,0,800,900)); f.Do(Act.Full); Ck("all monitors",f.Selection==new Rectangle(0,0,1600,900));
  Drag(f,700,500,650,480); Ck("redraw inside full, backwards",f.Selection==new Rectangle(650,480,51,21));
  using(Bitmap c=f.Crop()){ bool eq=true; for(int x=0;x<c.Width;x++)for(int y=0;y<c.Height;y++) if(c.GetPixel(x,y).ToArgb()!=src.GetPixel(650+x,480+y).ToArgb())eq=false; Ck("crop pixel exact",eq);}
  string saved=null; Size thumb=Size.Empty; f.Saved=delegate(string p,Bitmap b){saved=p;thumb=b.Size;};
  Point cp=f.Bar.CenterOf(Act.Save); foreach(string n in new string[]{"OnMouseDown","OnMouseUp"}) typeof(ToolPanel).GetMethod(n,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f.Bar,new object[]{new MouseEventArgs(MouseButtons.Left,1,cp.X,cp.Y,0)});
  Ck("save button "+saved,saved!=null&&File.Exists(saved)&&thumb==new Size(51,21)); using(Image im=Image.FromFile(saved)) Ck("png size",im.Size==new Size(51,21)); Ck("closed",f.IsDisposed);
  // редактор
  f=New(s,StartMode.Area,Bg()); Drag(f,20,120,780,600); Bitmap clean=f.Crop();
  Act[] ts={Act.Pen,Act.Marker,Act.Line,Act.Arrow,Act.Rect,Act.Ellipse,Act.Blur}; int i=0;
  foreach(Act t in ts){ Bitmap b4=f.Crop(); K(f,s.Keymap[t]); s.Color=i%2==0?Color.FromArgb(232,38,38):Color.FromArgb(255,214,10); s.Level=i%3; int x=40+(i%4)*180,y=150+(i/4)*200; M(f,"OnMouseDown",x,y);M(f,"OnMouseMove",x+60,y+100);M(f,"OnMouseMove",x+140,y+60);M(f,"OnMouseUp",x+140,y+(t==Act.Blur?120:60)); i++; Ck("draw "+t,f.Tool==t&&f.ShapeCount==i&&Diff(b4,f.Crop())>20); }
  K(f,Keys.T); s.Level=1; s.Color=Color.White; M(f,"OnMouseDown",600,400); f.Input.Text="Привет, мир"; typeof(OverlayForm).GetMethod("CommitText",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,null); i++; Ck("text drawn",f.ShapeCount==i);
  M(f,"OnMouseMove",400,300); Ck("no hover while drawing tool",f.Hover.IsEmpty); Snap(f,o+"/editor.png");
  Bitmap done=f.Crop(); for(int n=0;n<i;n++)K(f,Keys.Control|Keys.Z); Ck("undo all = original",f.ShapeCount==0&&Diff(clean,f.Crop())==0); for(int n=0;n<i;n++)K(f,Keys.Control|Keys.Y); Ck("redo all = same",Diff(done,f.Crop())==0);
  K(f,Keys.Escape); Ck("esc drops tool first",!f.IsDisposed&&f.Tool==Act.Area); K(f,Keys.Escape); Ck("esc closes",f.IsDisposed);
  // анимации включены: всё равно закрывается и сохраняет
  Anim.Enabled=true; f=New(s,StartMode.Area,Bg()); Pump(300); Drag(f,10,10,300,200); Dbl(f,650,450); Pump(120); Snap(f,o+"/anim_mid.png"); Pump(300); Ck("animated window select lands",f.Selection==B.Bounds);
  saved=null; f.Saved=delegate(string p,Bitmap b){saved=p;}; f.Do(Act.Save); Ck("not closed instantly (animating)",!f.IsDisposed); Pump(150); Snap(f,o+"/anim_close.png"); Pump(500); Ck("closed after animation, saved",f.IsDisposed&&saved!=null&&File.Exists(saved));
  Toast.Popup("Скриншот сохранён","Снимок 2026-12-15 12-00-00.png\nНажмите, чтобы показать в папке",src,saved,false); Pump(500);
  foreach(Form tf in Application.OpenForms) if(tf is Toast){ Screen(tf,o+"/toast.png"); Ck("toast visible", tf.Opacity>0.95); }
  Anim.Enabled=false;
  // настройки
  SettingsForm sf=new SettingsForm(s,delegate{return null;},Icon.ExtractAssociatedIcon(typeof(T).Assembly.Location)); sf.Show(); Ck("no default conflict",sf.FindConflict()==null);
  string md=Path.Combine(o,"move"); if(Directory.Exists(md)) Directory.Delete(md,true); string mo=Path.Combine(md,"old.ini"), mn=Path.Combine(md,"new","settings.ini");
  Ck("nothing to move",!Settings.CopyOldSettings(mo,mn)); Directory.CreateDirectory(md); File.WriteAllText(mo,"lang=ja");
  Ck("old settings moved",Settings.CopyOldSettings(mo,mn) && Settings.Load(mn).Language=="ja" && File.Exists(mo));
  File.WriteAllText(mn,"lang=de"); Ck("new settings kept",!Settings.CopyOldSettings(mo,mn) && Settings.Load(mn).Language=="de");
  for(int p=0;p<4;p++){ sf.ShowPage(p); Screen(sf,o+"/settings"+p+".png"); }
  sf.BoxFor(Act.Pen).Value=Keys.M; sf.Commit(); Ck("conflict shown: "+sf.Error,!sf.IsDisposed&&sf.Error.Length>0); sf.ShowPage(2); Screen(sf,o+"/settings_err.png");
  sf.BoxFor(Act.Pen).Value=Keys.F2; Ck("error cleared",sf.Error.Length==0); sf.Commit(); s=Settings.Load(Path.Combine(o,"s.ini")); Ck("rebind saved",s.Keymap[Act.Pen]==Keys.F2&&s.ActFor(Keys.P)==Act.None);
  f=New(s,StartMode.Area,Bg()); Drag(f,20,120,780,600); K(f,Keys.P); Ck("old key dead",f.Tool==Act.Area); K(f,Keys.F2); Ck("new key works",f.Tool==Act.Pen); f.Close();
  var real=Native.VisibleWindows(SystemInformation.VirtualScreen); Ck("real windows found: "+real.Length,real.Length>0); foreach(var w in real) Console.WriteLine("     "+w.Bounds+" "+(w.Title.Length>40?w.Title.Substring(0,40):w.Title));
  return bad; } }
