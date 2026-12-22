using System;
using WrongWay;

static class RadioCheck
{
    static void Check(bool success, string name)
    {
        if (!success) throw new Exception(name);
        Console.WriteLine("OK "+name);
    }
    static double Rms(RadioMixer mixer,int n)
    {
        var audio=new float[n];
        mixer.Render(audio,1,48000);
        double total=0;
        foreach(float value in audio) total+=value*value;
        return Math.Sqrt(total/n);
    }
    static void Main()
    {
        var mixer=new RadioMixer();
        var input=new float[1920];
        var frame=new byte[320];
        for(int i=0;i<960;i++) input[2*i]=input[2*i+1]=(float)(.36*Math.Sin(2*Math.PI*850*i/48000));
        RadioCodec.Encode(input,2,frame);
        Check(Math.Abs(RadioCodec.Decode(frame[4])-input[26])<.02,"48 kHz stereo downmix");
        var mono=new float[320];
        for(int i=0;i<320;i++) mono[i]=(i-160)/160f;
        var packed=new byte[320];
        RadioCodec.Encode(mono,1,packed);
        double worst=0;
        for(int i=0;i<320;i++) worst=Math.Max(worst,Math.Abs(mono[i]-RadioCodec.Decode(packed[i])));
        Check(worst<.023,"16 kHz mono full range");
        var wrap=new RadioMixer();
        Check(wrap.Accept(uint.MaxValue,frame) && wrap.Accept(0,frame) && !wrap.Accept(uint.MaxValue,frame),"sequence wrap");
        var single=new RadioMixer();
        single.Accept(1,frame);
        single.Accept(2,null);
        Check(Rms(single,960)>.1,"short transmission");
        Check(Rms(mixer,960)==0,"idle silence");
        Check(mixer.Accept(23,frame) && !mixer.Accept(23,frame) && !mixer.Accept(22,frame),"duplicates and late packets");
        mixer.Accept(25,frame);
        Check(Rms(mixer,960)>.1 && Rms(mixer,960)<.05 && Rms(mixer,960)>.1,"one missing packet and recovery");
        mixer.Timeout();
        Check(Rms(mixer,200)>.02,"release click");
        Rms(mixer,4800);
        Check(Rms(mixer,960)<.00001,"lost release timeout");
        mixer.Disturb(false);
        Check(Rms(mixer,4800)>.05,"bump interference");
        Rms(mixer,12000);
        Check(Rms(mixer,960)<.00001,"bump clears");
        mixer.Disturb(true);
        Rms(mixer,15000);
        Check(Rms(mixer,4800)>.05,"stronger sustained map interference");
        Rms(mixer,16000);
        Check(Rms(mixer,960)<.00001,"map interference clears");
        for(uint i=26;i<200;i++) mixer.Accept(i,frame);
        mixer.Accept(200,null);
        Rms(mixer,16000);
        Check(Rms(mixer,960)<.00001,"bounded backlog");
    }
}
