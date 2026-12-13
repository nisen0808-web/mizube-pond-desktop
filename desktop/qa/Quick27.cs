using System;
using System.Reflection;
using System.Windows.Forms;

// Exercise the real preview key handler and menu callbacks on a never-shown
// form. Do not call Start(), Host.Run(), BeginDesk() or the apply button.
public static class Quick27 {
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static void Need(bool ok,string what){if(!ok)throw new Exception(what);}
    [STAThread] public static int Main() {
        Application.EnableVisualStyles();
        Type runner=typeof(Host).GetNestedType("Runner",BindingFlags.NonPublic);
        Type player=typeof(Host).GetNestedType("Player",BindingFlags.NonPublic);
        using(var run=(IDisposable)Activator.CreateInstance(runner,Instance,null,new object[]{true,null,null},null))
        using(var view=(Form)Activator.CreateInstance(player,Instance,null,new object[]{run},null)){
            var handleKey=player.GetMethod("ProcessCmdKey",Instance|BindingFlags.DeclaredOnly);
            var pos=runner.GetField("position",Instance);
            var current=runner.GetProperty("Current",Instance);
            var sky=runner.GetField("skyPosition",Instance);
            var paused=runner.GetField("paused",Instance);
            var dirty=runner.GetField("dirty",Instance);
            var scene=runner.GetMethod("SeekScene",Instance);
            var surface=(Panel)player.GetField("surface",Instance).GetValue(view);
            Action<Keys> press=delegate(Keys key){
                dirty.SetValue(run,false);
                bool handled=(bool)handleKey.Invoke(view,new object[]{new Message(),key});
                Need(handled&&(bool)dirty.GetValue(run),"unhandled or no repaint for "+key);
            };
            press(Keys.Space);
            Need((bool)paused.GetValue(run),"pause failed");
            double oldSky=(double)sky.GetValue(run);
            Action<double> check=delegate(double expected) {
                double value=(double)pos.GetValue(run);
                Need(Math.Abs(value-expected)<.000001,"meadow expected "+expected+" got "+value);
                Need(Math.Abs((double)current.GetValue(run,null)-expected%300)<.000001,"train elapsed");
                Need((bool)paused.GetValue(run)&&(double)sky.GetValue(run)==oldSky,"unexpected resume/sky seek");
            };
            double[] marks={63.8,207.8,380.8,144,.5,32,93};
            for(int i=0;i<5;i++){
                scene.Invoke(run,new object[]{753.0,false});
                press((Keys)((int)Keys.D5+i));check(marks[i]);
                if(i<3) {
                    var dog=Renderer.SchnauzerAt((double)pos.GetValue(run)+1.2);
                    Need(dog.response==i&&dog.perched,"wrong encounter");
                }
                press(Keys.Right);check(marks[i]+5);
                press((Keys)((int)Keys.NumPad5+i));check(marks[i]);
                Console.WriteLine("Key {0} / numpad -> {1:F1}s",5+i,marks[i]);
            }
            press(Keys.D0);check(93);
            press(Keys.F8);check(32);
            press(Keys.NumPad0);check(93);
            int choices=0;
            foreach(ToolStripItem entry in surface.ContextMenuStrip.Items){
                if(entry is ToolStripSeparator)continue;
                dirty.SetValue(run,false);
                entry.PerformClick();
                check(marks[choices++]);
                Need((bool)dirty.GetValue(run),"menu did not repaint");
            }
            Need(choices==marks.Length,"missing context menu scenes");
            // Old train keys and the scrubber use the current 300s lap.
            press(Keys.D7);check(380.8);
            press(Keys.D1);check(309.1);
            press(Keys.D2);check(381.1);
            press(Keys.NumPad3);check(453.45);
            press(Keys.D4);check(527.45);
            var scrub=player.GetField("progress",Instance).GetValue(view);
            int width=((Control)scrub).Width;
            Need(width>1,"scrubber width");
            scrub.GetType().GetMethod("MoveTo",Instance).Invoke(scrub,new object[]{width-1});
            check(599.999);
            foreach(double edge in new double[]{300,600,900}){
                scene.Invoke(run,new object[]{edge-2.25,false});
                press(Keys.Right);check((edge+2.75)%900);
                press(Keys.Left);check(edge-2.25);
            }
            Need(!view.Visible&&runner.GetField("layer",Instance).GetValue(run)==null&&
                 !(bool)runner.GetField("startupChecked",Instance).GetValue(run),"preview isolation");
            press(Keys.Space);
            Need(!(bool)paused.GetValue(run),"resume failed");
            Console.WriteLine("PASS 5-9, 0, numpad, F8, seven menu targets, train keys, scrubber, arrows across 300/600/900s. Preview hidden, no desktop or login changes.");
        }
        return 0;
    }
}
