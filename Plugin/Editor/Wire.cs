using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.IO;

namespace TogetherStudio {
internal sealed class Wire : IDisposable {
    internal const int Limit=64*1024*1024;
    internal sealed class Link {
        internal readonly string id=Guid.NewGuid().ToString("N");
        internal string name;
        internal volatile bool ready;
        internal readonly TcpClient socket;
        internal readonly BlockingCollection<byte[]> output=new BlockingCollection<byte[]>(256);
        long pending;
        internal Link(TcpClient s){socket=s;}
        internal void Send(string json){
            var bytes=Encoding.UTF8.GetBytes(json);
            try{if(bytes.Length>Limit || Interlocked.Add(ref pending,bytes.Length)>Limit*2L || !output.TryAdd(bytes)) Close();}catch(InvalidOperationException){Close();}
        }
        internal void Drain(NetworkStream stream){
            foreach(var b in output.GetConsumingEnumerable()){
                var size=BitConverter.GetBytes(IPAddress.HostToNetworkOrder(b.Length));
                stream.Write(size,0,4);stream.Write(b,0,b.Length);
                Interlocked.Add(ref pending,-b.Length);
            }
        }
        internal void Close(){socket.Close();}
    }
    internal class Item {internal Link link;internal string json,error;}
    readonly ConcurrentQueue<Item> events=new ConcurrentQueue<Item>();
    readonly ConcurrentDictionary<string,Link> links=new ConcurrentDictionary<string,Link>();
    TcpListener listener;
    volatile bool stopped;
    long queued;
    internal bool Next(out Item item){
        if(!events.TryDequeue(out item))return false;
        Interlocked.Add(ref queued,-(item.json==null?0:item.json.Length));return true;
    }
    static void Run(ThreadStart f){new Thread(f){IsBackground=true}.Start();}
    internal void Listen(IPAddress ip,int port){
        listener=new TcpListener(ip,port);listener.Start();
        Run(()=>{try{while(!stopped){
            var client=listener.AcceptTcpClient();
            if(stopped||links.Count>=32){client.Close();continue;}
            Run(()=>Pump(client,null,0));
        }}catch(Exception e){if(!stopped)events.Enqueue(new Item{error=e.Message});}});
    }
    internal void Connect(string host,int port){Run(()=>Pump(new TcpClient(),host,port));}
    static byte[] Read(NetworkStream stream,int size){
        var b=new byte[size];
        for(int n=0;n<size;){
            int r=stream.Read(b,n,size-n);
            if(r==0)throw new EndOfStreamException("Connection closed");
            n+=r;
        }
        return b;
    }
    void Pump(TcpClient socket,string host,int port){
        var l=new Link(socket);links[l.id]=l;string error="Disconnected";
        try{
            if(stopped)return;
            if(host!=null){
                var op=socket.BeginConnect(host,port,null,null);
                if(!op.AsyncWaitHandle.WaitOne(8000))throw new TimeoutException("Connection timed out");
                socket.EndConnect(op);
            }
            socket.NoDelay=true;socket.SendTimeout=30000;
            var stream=socket.GetStream();
            Run(()=>{try{l.Drain(stream);}catch{l.Close();}});
            events.Enqueue(new Item{link=l});
            while(!stopped){
                socket.ReceiveTimeout=l.ready?120000:30000;
                int n=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(Read(stream,4),0));
                if(n<1||n>Limit||(!l.ready&&host==null&&n>4096))throw new IOException("Invalid packet size");
                var json=Encoding.UTF8.GetString(Read(stream,n));
                if(Interlocked.Add(ref queued,json.Length)>Limit*2L||events.Count>4096)throw new IOException("Queue full");
                events.Enqueue(new Item{link=l,json=json});
            }
        }catch(Exception e){error=e.Message;}
        finally{
            l.Close();l.output.CompleteAdding();Link old;links.TryRemove(l.id,out old);
            events.Enqueue(new Item{link=l,error=error});
        }
    }
    public void Dispose(){stopped=true;if(listener!=null)listener.Stop();foreach(var l in links.Values)l.Close();}
}
}


