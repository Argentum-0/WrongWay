using System;


namespace WrongWay
{
    // One independently decodable, mono 20 ms packet. Log companding keeps quiet speech audible.
    internal static class RadioCodec
    {
        public const int Rate = 16000;
        public const int Samples = Rate / 50;
        public const int Header = sizeof(uint);
        static readonly float[] levels = BuildLevels();

        static float[] BuildLevels()
        {
            var table = new float[256];
            for (int i=0; i<table.Length; i++)
            {
                float magnitude = (float)((Math.Pow(256,(i & 127)/127.0)-1)/255);
                table[i] = i<128 ? magnitude : -magnitude;
            }
            return table;
        }

        public static float Decode(byte code) => levels[code];

        public static void Encode(float[] input, int channels, byte[] output)
        {
            int frames = input.Length/channels;
            for (int i=0; i<Samples; i++)
            {
                int first = i*frames/Samples;
                int last = Math.Max(first+1,(i+1)*frames/Samples);
                float sum=0;
                for (int j=first*channels;j<last*channels;j++) sum+=input[j];
                float sample = Math.Max(-1f,Math.Min(1f,sum/((last-first)*channels)));
                int code = (int)Math.Round(127*Math.Log(1+255*Math.Abs(sample))/5.545177444479562);
                output[i] = (byte)(code | (sample<0 ? 128 : 0));
            }
        }
    }

    // The main thread writes whole packets. The audio thread consumes at the output device rate.
    internal sealed class RadioMixer
    {
        const int Frame = RadioCodec.Samples;
        readonly float[] ring = new float[Frame*9];
        int read, count;
        bool playing, carrier, haveSequence;
        uint lastSequence;
        double phase;
        float dc, low, previous, click, clickSign, interference, staticLevel;
        uint random = 193047;

        public void Click(bool down)
        {
            lock (ring) { click=1; clickSign=down ? 1 : -1; }
        }

        public void Disturb(bool dropped)
        {
            lock (ring) interference = Math.Max(interference, dropped ? .57f : .22f);
        }

        public bool Accept(uint sequence, byte[] packet)
        {
            lock (ring)
            {
                int step = unchecked((int)(sequence-lastSequence));
                if (haveSequence && step<=0) return false;
                haveSequence=true;
                lastSequence=sequence;
                if (packet==null)
                {
                    if (carrier) Click(false);
                    carrier=false;
                    return true;
                }
                if (!carrier)
                {
                    Click(true);
                    carrier=true;
                }
                else if (step>1)
                {
                    // Conceal a short gap without ever waiting for retransmission.
                    if (step<=3)
                        for(int i=0;i<Frame*(step-1);i++) Write(0);
                    else { count=0; playing=false; }
                }
                if (count>ring.Length-Frame)
                {
                    read=(read+count-Frame*2)%ring.Length;
                    count=Frame*2;
                }
                for (int i=0;i<Frame;i++) Write(RadioCodec.Decode(packet[i]));
                return true;
            }
        }

        void Write(float value)
        {
            if (count==ring.Length) { read=(read+1)%ring.Length; count--; }
            ring[(read+count)%ring.Length]=value;
            count++;
        }

        // Also closes the carrier when the release packet was lost.
        public void Timeout()
        {
            lock (ring)
            {
                if (carrier) Click(false);
                carrier=false;
            }
        }

        public void Render(float[] data, int channels, int rate)
        {
            lock (ring)
            {
                if (!playing && (count>=Frame*2 || (!carrier && count>0))) playing=true;
                float dt=1f/rate;
                double ratio=(double)RadioCodec.Rate/rate;
                float hp=1-(float)Math.Exp(-2*Math.PI*320/rate);
                float lp=1-(float)Math.Exp(-2*Math.PI*3150/rate);
                float decay=(float)Math.Exp(-230.0/rate);
                for (int i=0;i<data.Length;i+=channels)
                {
                    float sample=0;
                    if (playing && count>0)
                    {
                        float a=ring[read], b=count>1 ? ring[(read+1)%ring.Length] : a;
                        sample=a+(b-a)*(float)phase;
                        phase+=ratio;
                        while (phase>=1 && count>0)
                        {
                            phase--;
                            read=(read+1)%ring.Length;
                            count--;
                        }
                        if (count==0) { playing=false; phase=0; }
                    }
                    dc+=hp*(sample-dc);
                    low+=lp*(sample-dc-low);
                    previous+=lp*(low-previous);
                    random=unchecked(1664525u*random+1013904223u);
                    float noise=(random>>8)*(2f/16777216)-1;
                    float jam=Math.Min(1,interference*14);
                    interference=Math.Max(0,interference-dt);
                    staticLevel+=.01f*((carrier || playing ? .011f : 0)-staticLevel);
                    float voice=previous*2.7f;
                    voice=voice/(1+Math.Abs(voice))*(1-.83f*jam);
                    float effects = noise*(staticLevel+jam*.15f+click*.21f)+click*clickSign*.065f;
                    float value = voice * SoundLevels.VoiceChat + effects * SoundLevels.Effects;
                    click*=decay;
                    if (click<.00001f) click=0;
                    value=Math.Max(-.95f,Math.Min(.95f,value));
                    for (int c=0;c<channels;c++) data[i+c]=value;
                }
            }
        }
    }
}
