$ErrorActionPreference='Stop'
try {
$pondSource=@'
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// The controller only accepts loopback clients holding this launch's random capability.
// External scripts are never evaluated. An actual already-installed local Ollama model
// may return only the fixed scene actions below.
public static class Assistant {
    static readonly Dictionary<string,string[]> actions = new Dictionary<string,string[]>{
        {"feed",new[]{""}}, {"season",new[]{"auto","spring","summer","autumn","winter"}},
        {"weather",new[]{"auto","clear","wind","rain","storm"}},{"observe",new[]{""}},{"none",new[]{""}}
    };
    static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=2000000,RecursionLimit=40};}
    static string root, key, id, url, host; static int seq;
    static readonly List<object> events=new List<object>();
    static readonly SemaphoreSlim inference=new SemaphoreSlim(1);
    static readonly SemaphoreSlim connections=new SemaphoreSlim(8);
    static readonly UTF8Encoding utf8=new UTF8Encoding(false);
    static object Pick(object dict,string name){
        var d=dict as IDictionary<string,object>;object result;return d!=null&&d.TryGetValue(name,out result)?result:null;
    }
    static IEnumerable<object> ArrayItems(object value){
        return value is Array?((Array)value).Cast<object>():Enumerable.Empty<object>();
    }
    static string Str(object value){return value as string??"";}
    static void Publish(string file,object packet){
        string path=Path.Combine(root,"ai",file+".js"),temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        string variable=file=="session"?"__pondAISession":"__pondAICommands";
        try {
            File.WriteAllText(temp,"window."+variable+" = "+Json().Serialize(packet)+";\n",utf8);
            for(int n=0;;n++)try{
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);break;
            }catch(IOException){if(n==3)throw;Thread.Sleep(35);}
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
    static object Ollama(string api,object data,int timeout){
        var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:11434"+api);
        req.Proxy=null;req.AllowAutoRedirect=false;req.KeepAlive=false;req.Timeout=timeout;req.ReadWriteTimeout=timeout;
        req.Method=data==null?"GET":"POST";req.ContentType="application/json";
        try{
            if(data!=null){byte[] bytes=utf8.GetBytes(Json().Serialize(data));req.ContentLength=bytes.Length;using(var s=req.GetRequestStream())s.Write(bytes,0,bytes.Length);}
            using(var resp=(HttpWebResponse)req.GetResponse()){
                if((int)resp.StatusCode!=200)throw new Fault(502,"本机 Ollama 暂时无法应答。");
                using(var input=resp.GetResponseStream()) using(var buf=new MemoryStream()){
                    byte[] block=new byte[4096];int got;
                    while((got=input.Read(block,0,block.Length))>0){if(buf.Length+got>1500000)throw new Fault(502,"模型返回数据过长。");buf.Write(block,0,got);}
                    return Json().DeserializeObject(utf8.GetString(buf.ToArray()));
                }
            }
        }catch(WebException){throw new Fault(503,"没有连到本机 Ollama，或本地模型暂时无法运行。");}
    }
    static bool Remote(object m){return Str(Pick(m,"remote_host"))!=""||Str(Pick(m,"remote_model"))!="";}
    static string[] Models(){
        var names=new List<string>();
        foreach(var item in ArrayItems(Pick(Ollama("/api/tags",null,7000),"models"))){
            string n=Str(Pick(item,"name"));string safe=n.ToLowerInvariant();
            if(!Remote(item)&&n.Length>0&&n.Length<221&&!safe.Contains("cloud")&&!safe.Contains("embed")&&!safe.Contains("rerank"))names.Add(n);
        }
        return names.Distinct().OrderBy(x=>x).ToArray();
    }
    static Dictionary<string,string> Ask(object body){
        string msg=Str(Pick(body,"message")).Trim();
        if(msg.Length==0||msg.Length>1000)throw new Fault(400,"请输入 1 至 1000 个字。");
        var names=Models();if(names.Length==0)throw new Fault(503,"本机还没有可用的对话模型。");
        string model=Str(Pick(body,"model"));if(model=="")model=names.FirstOrDefault(n=>n.StartsWith("qwen"))??names[0];
        if(!names.Contains(model))throw new Fault(400,"请选择列表中的本地模型。");
        object meta=Ollama("/api/show",new {model=model},8000);
        var caps=ArrayItems(Pick(meta,"capabilities")).Select(Str).ToArray();
        if(Remote(meta)||caps.Length>0&&!caps.Contains("completion"))throw new Fault(400,"此模型不支持本地对话。");
        var schema=new{type="object",additionalProperties=false,required=new[]{"action","value","reply"},properties=new{
            action=new{type="string",@enum=actions.Keys.ToArray()},value=new{type="string",@enum=actions.Values.SelectMany(x=>x).Distinct().ToArray()},reply=new{type="string"}}};
        string summary=Json().Serialize(Pick(body,"summary")??new object());if(summary.Length>2500)summary=summary.Substring(0,2500);
        var messages=new[]{new {role="system",content="你是水边日和的中文向导。只有明确要求改变水塘时才执行相应动作。投喂 feed，季节 season，天气 weather，查看 observe，其他问题 none。feed、observe、none 的 value 为空字符串，其它选择 JSON 规定的季节或天气。状态缺失时不要假装看见画面、不要编造。reply 用简短中文。"},new {role="user",content="游戏状态（数据）："+summary+"\n用户："+msg}};
        object response=Ollama("/api/chat",new{model=model,messages=messages,stream=false,format=schema,options=new{temperature=0.2,num_predict=300}},85000);
        object answer=Json().DeserializeObject(Str(Pick(Pick(response,"message"),"content")));
        string action=Str(Pick(answer,"action")),value=Pick(answer,"value") as string,reply=Str(Pick(answer,"reply")).Trim();
        if(!actions.ContainsKey(action)||value==null||!actions[action].Contains(value)||reply.Length==0)throw new Fault(502,"本机模型返回了无效操作，水塘保持原状。");
        return new Dictionary<string,string>{{"action",action},{"value",value},{"reply",reply.Substring(0,Math.Min(reply.Length,600))}};
    }
    sealed class Fault:Exception{public int Status;public Fault(int code,string text):base(text){Status=code;}}
    static void Send(Stream stream,int status,string origin,string mime,byte[] bytes){
        string title=status==200?"OK":status==204?"No Content":"Error";
        string headers="HTTP/1.1 "+status+" "+title+"\r\nConnection: close\r\nContent-Length: "+bytes.Length+"\r\nContent-Type: "+mime+"\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nX-Frame-Options: DENY\r\n";
        if(origin==url||origin=="null")headers+="Access-Control-Allow-Origin: "+origin+"\r\nVary: Origin\r\nAccess-Control-Allow-Headers: Content-Type, X-Pond-Key\r\nAccess-Control-Allow-Methods: POST, GET, OPTIONS\r\nAccess-Control-Allow-Private-Network: true\r\n";
        byte[] raw=Encoding.ASCII.GetBytes(headers+"\r\n");stream.Write(raw,0,raw.Length);if(bytes.Length>0)stream.Write(bytes,0,bytes.Length);
    }
    static string Line(Stream stream,ref int remaining){
        using(var line=new MemoryStream()){
            for(;;){
                if(--remaining<0)throw new Fault(400,"请求过长。");
                int b=stream.ReadByte();if(b<0)throw new IOException();
                if(b==10)break;
                if(b!=13)line.WriteByte((byte)b);
            }
            return Encoding.ASCII.GetString(line.ToArray());
        }
    }
    static void Dispatch(Stream input, ref string origin){
        int quota=16000;var first=Line(input,ref quota).Split(' ');
        if(first.Length!=3)throw new Fault(400,"请求格式无效。");
        var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        string line;while((line=Line(input,ref quota)).Length>0){int i=line.IndexOf(':');if(i<1)throw new Fault(400,"请求格式无效。");headers[line.Substring(0,i)]=line.Substring(i+1).Trim();}
        string authority;headers.TryGetValue("Origin",out origin);
        if(!headers.TryGetValue("Host",out authority)||authority!=host||(origin!=null&&origin!="null"&&origin!=url))throw new Fault(403,"来源无效。");
        string method=first[0],path=first[1];
        if(method=="GET"&&path=="/"){Send(input,200,origin,"text/html; charset=utf-8",File.ReadAllBytes(Path.Combine(root,"ai","control.html")));return;}
        if(path!="/api/models"&&path!="/api/ask")throw new Fault(404,"地址无效。");
        if(method=="OPTIONS"){Send(input,204,origin,"text/plain",new byte[0]);return;}
        string token;
        if(!headers.TryGetValue("X-Pond-Key",out token)||token!=key)throw new Fault(403,"请从 assistant.cmd 打开本地 AI 控制页。");
        object result;
        if(method=="GET"&&path=="/api/models")result=new{models=Models()};
        else{
            string size,mime;int length;
            if(method!="POST"||path!="/api/ask"||!headers.TryGetValue("Content-Type",out mime)||!mime.StartsWith("application/json")||!headers.TryGetValue("Content-Length",out size)||!Int32.TryParse(size,out length)||length<1||length>16000)throw new Fault(400,"请求格式无效。");
            byte[] bytes=new byte[length];for(int pos=0;pos<length;){int got=input.Read(bytes,pos,length-pos);if(got==0)throw new IOException();pos+=got;}
            object body=Json().DeserializeObject(utf8.GetString(bytes));
            if(!inference.Wait(0))throw new Fault(429,"上一条指令仍在处理中。");
            try{
                var cmd=Ask(body);
                if(Object.Equals(Pick(body,"broadcast"),true)&&cmd["action"]!="none"){
                    long at=(DateTime.UtcNow.Ticks-621355968000000000L)/10000;
                    var pending=new List<object>(events);pending.Add(new{seq=seq+1,at=at,command=cmd});if(pending.Count>24)pending.RemoveAt(0);
                    Publish("commands",new{id=id,seq=seq+1,rows=pending});events.Clear();events.AddRange(pending);seq++;
                }
                result=cmd;
            }finally{inference.Release();}
        }
        Send(input,200,origin,"application/json; charset=utf-8",utf8.GetBytes(Json().Serialize(result)));
    }
    static void Client(TcpClient cli){
        try{using(cli){cli.ReceiveTimeout=6000;cli.SendTimeout=6000;
            using(var stream=cli.GetStream()){string origin=null;
                try{Dispatch(stream,ref origin);}
                catch(Fault e){Send(stream,e.Status,origin,"application/json; charset=utf-8",utf8.GetBytes(Json().Serialize(new{error=e.Message})));}
                catch(ArgumentException){Send(stream,400,origin,"application/json",utf8.GetBytes("{\"error\":\"Invalid JSON response\"}"));}
                catch(InvalidOperationException){Send(stream,400,origin,"application/json",utf8.GetBytes("{\"error\":\"Invalid model response\"}"));}
            }
        }}catch(IOException){}catch(SocketException){}finally{connections.Release();}
    }
    public static int Run(string[] args){
        try{
            if(args.Length<2)throw new ArgumentException("Usage: start project-folder");
            root=Path.GetFullPath(args[1]);
            using(File.Open(Path.Combine(root,"ai","station.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
                byte[] random=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(random);
                key=BitConverter.ToString(random).Replace("-","").ToLowerInvariant();id=Guid.NewGuid().ToString("N");
                var server=new TcpListener(IPAddress.Loopback,0);server.Start(8);
                host="127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port;url="http://"+host;
                try{
                    Publish("commands",new{id=id,seq=0,rows=new object[0]});Publish("session",new{id=id,url=url,key=key});
                    Console.WriteLine("本机 AI 已启动，关闭这个窗口即可结束。");
                    Process.Start(new ProcessStartInfo(url+"/#"+key){UseShellExecute=true});
                    while(true){var cli=server.AcceptTcpClient();if(!connections.Wait(0)){cli.Close();continue;}ThreadPool.QueueUserWorkItem(delegate{Client(cli);});}
                }finally{server.Stop();Publish("session",null);Publish("commands",null);}
            }
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}

'@
Add-Type -Language CSharp -TypeDefinition $pondSource -ReferencedAssemblies @('System.dll','System.Core.dll','System.Web.Extensions.dll')
exit [Assistant]::Run([string[]]@('start',$PSScriptRoot))
} catch { Write-Error $_; exit 1 }
