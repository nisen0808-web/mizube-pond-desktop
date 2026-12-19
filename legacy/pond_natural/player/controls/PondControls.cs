using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PondControls {
    public class DesktopState {
        public bool active { get; set; }
        public bool paused { get; set; }
        public string scene { get; set; }
        public int width { get; set; }
        public int height { get; set; }
        public string SceneName {
            get { return scene == "pond" ? "锦鲤水塘" : scene == "forest" ? "树林" : "其他影片"; }
        }
        public string Summary {
            get {
                if (!active) return "桌面尚未启动";
                return SceneName + (paused ? " · 已暂停" : " · 播放中");
            }
        }
    }

    internal static class ControlLanguage {
        internal static readonly string[] Intents = {
            "pond", "forest", "pause", "resume", "status", "footage", "animals", "weather", "ability", "quality", "help", "unknown"
        };
        internal static string Parse(string raw) {
            string s = Regex.Replace((raw ?? "").Trim().ToLowerInvariant(), @"\s+", "");
            s = s.TrimEnd('。', '！', '!', '，', ',');
            s = Regex.Replace(s, "^(请帮我|麻烦帮我|能不能帮我|帮我|麻烦|请)", "");
            s = Regex.Replace(s, "(一下吧|一下|吧)$", "");
            if (Regex.IsMatch(s, "^(看鱼|看锦鲤|去水塘|回到水塘|切到水塘|看水塘|去鱼塘|鱼塘|水塘|我想看鱼|我想看看鱼|pond)$")) return "pond";
            if (Regex.IsMatch(s, "^(去树林|去森林|去林间|切到树林|看树林|看森林|树林|森林|我想去树林|forest)$")) return "forest";
            if (Regex.IsMatch(s, "^(暂停(播放|壁纸)?|停一下|先停|停一停|停|pause)$")) return "pause";
            if (Regex.IsMatch(s, "^(继续(播放)?|恢复(播放)?|接着放|接着播|resume)$")) return "resume";
            if (Regex.IsMatch(s, "(当前|现在|状态|暂停了吗|在播吗|正在播放)")) return "status";
            if (Regex.IsMatch(s, "(分辨率|像素|8k|4k|清晰度)")) return "quality";
            if (Regex.IsMatch(s, "(季节|春夏秋冬|风雨|天气|闪电|打雷|雷电|下雨|下雪)")) return "weather";
            if (Regex.IsMatch(s, "(长大|生长|繁殖|交配|产卵|投喂|喂鱼|微生物|有几条|有多少|乌龟|小虾|松鼠|兔子|蚂蚱)")) return "animals";
            if (Regex.IsMatch(s, "(拍摄|实拍|拍的|来源|素材|真假|真实|摄影)")) return "footage";
            if (Regex.IsMatch(s, "(设置|玩法|互动|功能|能做什么|操控|怎么用)")) return "ability";
            if (Regex.IsMatch(s, "^(help|帮助|指令|命令)[?？]?$")) return "help";
            return "unknown";
        }
        internal static string Command(string intent) {
            switch (intent) {
                case "pond": case "forest": return "switch " + intent;
                case "pause": case "resume": return intent;
                default: return null;
            }
        }
        internal static string Answer(string intent, DesktopState state) {
            switch (intent) {
                case "status": return state.Summary + "。";
                case "footage": return "锦鲤池是 Pixabay 发布在 Pexels 的俯拍实景（856951）。树林实拍来自 Serg Alesenko（Pexels 13879922）。两段分别约 16 秒，循环播放。";
                case "animals": return "你看到的锦鲤活动来自拍摄时的现场。这个实拍版能控制播放，无法追踪个体数量、喂食，或让影片里的动物成长、繁殖。";
                case "weather": return "天气和季节取决于镜头拍摄时的环境。实拍版可以切换水塘和树林，无法改变拍摄当天的风雨。";
                case "quality": return "两段桌面影片都是 7680×2160。锦鲤素材为 1280×720，树林素材为 1920×1080，均经过裁剪和放大。";
                case "ability": case "help": return "可输入“看鱼”“去树林”“暂停”“继续”，也可以询问素材来源、分辨率或播放状态。";
                default: return "我能回答这个桌面的素材和功能问题。可试试“现在是什么场景”或“这段鱼是怎么拍的”。";
            }
        }
    }

    internal static class Player {
        internal static readonly string PathToPlayer = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(Player).Assembly.Location), "..", "PondLive.exe"));
        internal static readonly string PathToEco = Path.Combine(Path.GetDirectoryName(PathToPlayer), "Eco", "PondEco.exe");
        internal static string Call(string args) {
            if (!File.Exists(PathToPlayer)) throw new IOException("找不到 PondLive.exe。请从完整的桌面文件夹启动控制面板。");
            bool readStatus = args == "status --json";
            var info = new ProcessStartInfo(PathToPlayer, args) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = readStatus,
                WorkingDirectory = Path.GetDirectoryName(PathToPlayer)
            };
            using (Process process = Process.Start(info)) {
                Task<string> output = readStatus ? process.StandardOutput.ReadToEndAsync() : null;
                if (!process.WaitForExit(20000)) {
                    process.Kill();
                    throw new IOException("桌面播放器响应超时。");
                }
                if (process.ExitCode != 0) throw new IOException("播放器没有完成操作。请检查影片是否与 PondLive.exe 放在一起，以及桌面是否已启动。");
                if (output == null) return "";
                if (!output.Wait(1800)) throw new IOException("未收到播放器的完整响应。");
                return output.Result.Trim();
            }
        }
        internal static DesktopState Status() {
            var json = new JavaScriptSerializer();
            string raw = Call("status --json");
            var obj = json.Deserialize<Dictionary<string, object>>(raw);
            if (obj == null || !obj.ContainsKey("active")) throw new IOException("无法读取桌面播放器的状态。");
            return json.Deserialize<DesktopState>(raw);
        }
        static void CallEco(string command) {
            var info = new ProcessStartInfo(PathToEco, command) {
                WorkingDirectory = Path.GetDirectoryName(PathToEco), UseShellExecute = false, CreateNoWindow = true
            };
            using (Process process = Process.Start(info)) {
                if (!process.WaitForExit(55000)) { process.Kill(); throw new IOException("生态桌面没有及时响应。"); }
                if (process.ExitCode != 0)
                    throw new IOException(command == "start" ? "生态桌面未能启动，已保留当前画面。" : "实拍已启动，但生态桌面未能退出，请重试。");
            }
        }
        internal static DesktopState SwitchToEco() {
            DesktopState previous = Status();
            CallEco("start");
            if (previous.active) Call("stop");
            return previous;
        }
        internal static DesktopState SwitchToFilm(string scene, bool? restorePause) {
            DesktopState previous = Status();
            Call("switch " + scene);
            DesktopState current = Status();
            if (!current.active || current.scene != scene)
                throw new IOException("实拍场景未能确认启动，已保留原桌面。");
            if (!previous.active && restorePause == true && !current.paused) {
                Call("pause");
                current = Status();
                if (!current.active || current.scene != scene || !current.paused)
                    throw new IOException("实拍未能恢复到暂停位置，已保留原桌面。");
            }
            if (File.Exists(PathToEco)) CallEco("stop");
            return current;
        }
    }

    internal static class LocalModel {
        internal static bool ModelNameOK(string name) {
            return name != null && Regex.IsMatch(name, @"^[A-Za-z0-9][A-Za-z0-9_/.:-]{0,170}$") &&
                name.IndexOf("cloud", StringComparison.OrdinalIgnoreCase) < 0;
        }
        static Dictionary<string, object> Post(string method, object body) {
            var json = new JavaScriptSerializer();
            var request = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:11434/api/" + method);
            request.Proxy = null;
            request.AllowAutoRedirect = false;
            request.Method = "POST";
            request.ContentType = "application/json; charset=utf-8";
            request.Timeout = 50000;
            request.ReadWriteTimeout = 50000;
            byte[] bytes = Encoding.UTF8.GetBytes(json.Serialize(body));
            request.ContentLength = bytes.Length;
            using (Stream stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
            using (var reply = (HttpWebResponse)request.GetResponse()) {
                if (reply.StatusCode != HttpStatusCode.OK) throw new IOException("本机模型未返回结果。");
                using (var reader = new StreamReader(reply.GetResponseStream(), Encoding.UTF8))
                    return json.Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
            }
        }
        internal static string ValidateDecision(string raw) {
            var obj = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(raw);
            object value;
            return obj != null && obj.TryGetValue("intent", out value) && ControlLanguage.Intents.Contains(value as string)
                ? (string)value : "unknown";
        }
        internal static string Classify(string model, string text, DesktopState state) {
            if (!ModelNameOK(model)) throw new IOException("请输入已下载的本机模型名称，例如 qwen3:4b。");
            Dictionary<string, object> show = Post("show", new { model = model });
            object remote;
            if ((show.TryGetValue("remote_model", out remote) && !String.IsNullOrWhiteSpace(Convert.ToString(remote))) ||
                (show.TryGetValue("remote_host", out remote) && !String.IsNullOrWhiteSpace(Convert.ToString(remote))))
                throw new IOException("这个模型使用远程服务。请选择已下载的本机模型。");
            var schema = new { type = "object", properties = new { intent = new { type = "string", @enum = ControlLanguage.Intents } },
                required = new[] {"intent"}, additionalProperties = false };
            const string instruction = "你是本地桌面指令分类器，只输出 JSON {intent:一个选项}。明确要求切换水塘或看鱼=pond，切换树林=forest，停止动作=pause，继续=resume。询问是否能做某事绝不执行动作。播放状态=status；实拍来源=footage；动物生长、繁殖、计数、物种、投喂=animals；季节天气=weather；分辨率=quality；控制能力=ability；用法=help；无关、矛盾、带否定或模糊命令=unknown。";
            var messages = new[] {
                new {role = "system", content = instruction + " 当前状态：" + state.Summary},
                new {role = "user", content = text}
            };
            var response = Post("chat", new { model = model, stream = false, messages = messages, format = schema,
                options = new { temperature = 0 } });
            object message, content;
            if (!response.TryGetValue("message", out message) || !(message is Dictionary<string, object>) ||
                !((Dictionary<string, object>)message).TryGetValue("content", out content) || !(content is string))
                throw new InvalidDataException("本机模型返回了无法识别的结果。");
            return ValidateDecision((string)content);
        }
    }

    internal sealed class PanelWindow : Form {
        readonly Label status = new Label();
        readonly TextBox query = new TextBox(), model = new TextBox(), response = new TextBox();
        readonly CheckBox ai = new CheckBox();
        readonly Button send = new Button();
        readonly List<Button> commands = new List<Button>();
        readonly Timer clock = new Timer();
        bool busy, refreshing;
        bool? previousFilmPause;
        int version;
        DesktopState state = new DesktopState();

        internal PanelWindow() {
            Text = "水塘桌面 · 控制";
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Microsoft YaHei UI", 10);
            ClientSize = new Size(492, 417);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(246, 249, 246);
            ForeColor = Color.FromArgb(30, 54, 45);
            var heading = new Label { Text = "水塘桌面", Font = new Font(Font.FontFamily, 17, FontStyle.Bold) };
            Place(heading, 18, 14, 165, 39);
            status.Text = "正在读取桌面状态…";
            status.TextAlign = ContentAlignment.MiddleRight;
            Place(status, 180, 15, 294, 37);
            string[] names = {"看鱼", "去树林", "暂停", "继续"};
            string[] intents = {"pond", "forest", "pause", "resume"};
            for (int i = 0; i < names.Length; i++) {
                string action = intents[i];
                var btn = new Button { Text = names[i], UseVisualStyleBackColor = true };
                btn.Click += async delegate { await Send(action, null); };
                commands.Add(btn);
                Place(btn, 18 + 115 * i, 62, 110, 39);
            }
            Place(new Label { Text = "指令或问题" }, 18, 121, 160, 25);
            query.MaxLength = 480;
            Place(query, 18, 147, 370, 32);
            send.Text = "发送";
            send.UseVisualStyleBackColor = true;
            send.Click += async delegate { if (query.Text.Trim().Length > 0) await Send(null, query.Text.Trim()); };
            Place(send, 396, 144, 78, 32);
            AcceptButton = send;
            response.ReadOnly = true;
            response.Multiline = true;
            response.ScrollBars = ScrollBars.Vertical;
            response.BackColor = Color.White;
            response.Text = "输入“看鱼”或“去树林”切换镜头。";
            Place(response, 18, 194, 456, 75);
            ai.Text = "用本机 Ollama 理解其他说法";
            ai.CheckedChanged += delegate { model.Enabled = ai.Checked; if (ai.Checked) model.Focus(); };
            Place(ai, 18, 284, 259, 31);
            model.AccessibleName = "Ollama 本机模型名";
            model.MaxLength = 170;
            model.Enabled = false;
            Place(new Label { Text = "模型名" }, 24, 323, 62, 26);
            Place(model, 87, 319, 220, 30);
            Place(new Label { Text = "例如 qwen3:4b", ForeColor = Color.DimGray }, 317, 323, 155, 26);
            var openEco = new Button { Text = "打开生态桌面", UseVisualStyleBackColor = true, Enabled = File.Exists(Player.PathToEco) };
            openEco.Click += async delegate {
                if (busy) return;
                if (!File.Exists(Player.PathToEco)) { response.Text = "没有找到 Eco 文件夹中的生态桌面。"; return; }
                busy = true;
                version++;
                try {
                    response.Text = "正在启动生态桌面…";
                    var before = await Task.Run(() => Player.SwitchToEco());
                    if (before.active) previousFilmPause = before.paused;
                    if (!IsDisposed) { response.Text = "生态桌面已启动。点击“看鱼”可切回实拍。"; status.Text = "已退出实拍"; }
                } catch (Exception ex) { if (!IsDisposed) response.Text = ex.Message; }
                finally { busy = false; }
            };
            Place(openEco, 18, 365, 143, 36);
            Place(new Label { Text = "切换到可投喂、观察生长的模拟场景。", ForeColor = Color.DimGray }, 169, 371, 305, 28);
            clock.Interval = 3000;
            clock.Tick += async delegate { await RefreshStatus(); };
            Shown += async delegate { query.Focus(); clock.Start(); await RefreshStatus(); };
            FormClosed += delegate { clock.Stop(); clock.Dispose(); };
        }
        void Place(Control c, int x, int y, int width, int height) {
            c.SetBounds(x, y, width, height);
            Controls.Add(c);
        }
        async Task RefreshStatus() {
            if (busy || refreshing) return;
            refreshing = true;
            int captured = version;
            try {
                var current = await Task.Run(() => Player.Status());
                if (!IsDisposed && captured == version) { state = current; status.Text = current.Summary; }
            } catch { if (!IsDisposed && captured == version) status.Text = "暂时无法读取桌面状态"; }
            finally { refreshing = false; }
        }
        async Task Send(string direct, string phrase) {
            if (busy) return;
            busy = true;
            version++;
            commands.ForEach(b => b.Enabled = false);
            send.Enabled = false;
            try {
                string intent = direct ?? ControlLanguage.Parse(phrase);
                if (intent == "unknown" && ai.Checked) {
                    response.Text = "正在询问本机模型…";
                    string localName = model.Text.Trim();
                    try { intent = await Task.Run(() => LocalModel.Classify(localName, phrase, state)); }
                    catch (WebException) { throw new IOException("无法使用这个本机模型。请确认 Ollama 已启动，并填写已下载的模型名。四个控制按钮仍可使用。"); }
                }
                string command = ControlLanguage.Command(intent);
                if (command != null) {
                    if (intent == "pond" || intent == "forest") {
                        state = await Task.Run(() => Player.SwitchToFilm(intent, previousFilmPause));
                        previousFilmPause = null;
                    } else {
                        await Task.Run(() => Player.Call(command));
                        state = await Task.Run(() => Player.Status());
                    }
                    if (IsDisposed) return;
                    status.Text = state.Summary;
                    response.Text = state.Summary + "。";
                } else {
                    if (IsDisposed) return;
                    if (intent == "status") {
                        state = await Task.Run(() => Player.Status());
                        if (IsDisposed) return;
                        status.Text = state.Summary;
                    }
                    response.Text = ControlLanguage.Answer(intent, state);
                }
            } catch (Exception ex) { if (!IsDisposed) response.Text = ex.Message; }
            finally {
                if (!IsDisposed) { commands.ForEach(b => b.Enabled = true); send.Enabled = true; }
                busy = false;
            }
        }
    }

    internal static class Program {
        [STAThread] static void Main() {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new PanelWindow());
        }
    }
}
