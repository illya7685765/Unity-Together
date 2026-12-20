using System;
using System.Threading;
using System.Net;
using System.Net.Sockets;
namespace TogetherStudio {
internal class Transport {
    static Wire.Item Read(Wire w){
        for(int i=0;i<1000;i++){Wire.Item e;if(w.Next(out e))return e;Thread.Sleep(5);}
        throw new Exception("Timeout");
    }
    static void Assert(bool condition){if(!condition)throw new Exception("Protocol mismatch");}
    public static void Main(){
        var probe=new TcpListener(IPAddress.Loopback,0);probe.Start();
        int port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
        using(var host=new Wire())
        using(var left=new Wire())
        using(var right=new Wire()){
            host.Listen(IPAddress.Loopback,port);
            left.Connect("127.0.0.1",port);var a=Read(left).link;var ha=Read(host).link;
            right.Connect("127.0.0.1",port);var b=Read(right).link;var hb=Read(host).link;
            a.Send("Вітання");Assert(Read(host).json=="Вітання");
            b.Send("hello");Assert(Read(host).json=="hello");
            ha.ready=hb.ready=a.ready=b.ready=true;
            string snap=new string('x',2000000);
            ha.Send(snap);hb.Send(snap);
            Assert(Read(left).json==snap&&Read(right).json==snap);
            for(int i=0;i<100;i++)a.Send("cube "+i);
            for(int i=0;i<100;i++){var pkt=Read(host);Assert(pkt.link==ha);hb.Send(pkt.json);}
            for(int i=0;i<100;i++)Assert(Read(right).json=="cube "+i);
            b.Send("remove");var end=Read(host);Assert(end.link==hb);ha.Send(end.json);Assert(Read(left).json=="remove");
            b.Close();Assert(Read(host).error!=null);
            Console.WriteLine("PASS | two peers, Unicode, 2 MB payloads, 100 ordered frames, reverse update and disconnect");
        }
    }
}
}
