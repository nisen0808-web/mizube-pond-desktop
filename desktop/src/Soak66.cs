using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

// Part of a single opt-in PerformanceLog. The first 24 hours are bounded
// by elapsed time, not frame count. A completed period can still contain
// gaps, sleep, pauses, zero visible frames or missing driver counters.
internal sealed class Soak66 {
    const double Day=86400;
    const int Unknown=0,Active=1,Pause=2,Saver=3,Sleep=4,Loading=5,Sliver=6,Throttled=7;
    internal struct Sample {
        internal double elapsed,visible,sliver,throttled,noFrame,paused,saver,sleep,loading,unknown,longestGap;
        internal int gaps;
        internal long frames,stamp;
        internal bool stableVisible,outside;
        internal bool Ended {get{return elapsed>=Day;}}
    }
    // Only the STA touches these fields. Capture returns a value copy to
    // the existing writer at the same point its submitted count is reset.
    readonly double start;
    readonly string started=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);
    internal double Deadline {get{return start+Day;}}
    double previous;
    int prior,previousFrames;
    Sample sample;
    internal Soak66(double now){start=previous=now;}
    static int Kind(string status){
        switch(status){
            case "visible":return Active;
            case "sliver":return Sliver;
            case "throttled":return Throttled;
            case "paused":case "window":case "covered":case "occluded":return Pause;
            case "sleep":return Sleep;
            case "saver":return Saver;
            case "loading":return Loading;
            default:return Unknown;
        }
    }
    // frames is the count within this CSV interval, capped by the caller
    // at Deadline even when the next poll lands a few milliseconds late.
    internal void Observe(double now,string status,int frames){
        if(sample.Ended){sample.outside=true;return;}
        if(now<previous || double.IsNaN(now) || double.IsInfinity(now))return;
        double elapsed=Math.Min(Day,now-start),dt=elapsed-sample.elapsed;
        int kind=Kind(status);
        bool gap=now-previous>(prior==Sleep?7.5:3);
        sample.outside=now-start>Day;
        sample.stableVisible=false;
        if(gap || kind!=prior || kind==Unknown || frames<previousFrames){
            sample.unknown+=dt;
            if(gap){
                sample.gaps++;
                sample.longestGap=Math.Max(sample.longestGap,dt);
            }
        }else if(kind==Pause)sample.paused+=dt;
        else if(kind==Saver)sample.saver+=dt;
        else if(kind==Sleep)sample.sleep+=dt;
        else if(kind==Loading)sample.loading+=dt;
        else if(frames==previousFrames)sample.noFrame+=dt;
        else if(dt>0){
            // Clipped and load-limited intervals are evidence of submissions,
            // but never of a full day of ordinary visible playback.
            if(kind==Sliver)sample.sliver+=dt;
            else if(kind==Throttled)sample.throttled+=dt;
            else{sample.visible+=dt;sample.stableVisible=true;}
            sample.frames+=frames-previousFrames;
        }else sample.unknown+=dt;
        previous=now;prior=kind;previousFrames=frames;sample.elapsed=elapsed;
    }
    internal Sample Capture(){
        previousFrames=0;
        sample.stamp=Stopwatch.GetTimestamp();
        return sample;
    }

    // Only the single diagnostic writer touches the following fields.
    // No per-sample arrays, additional PDH calls or unbounded queues.
    double nextSave,first,last;
    bool recordedEnd,savedEnd;
    int readings,gpuReadings,visibleReadings,missingBlocks,handlePeak;
    long peak=-1,gpuPeak=-1,firstVisible=-1,lastVisible=-1;
    internal void Record(Sample point,long bytes,int handles,long dedicated,long shared){
        if(recordedEnd || point.elapsed<=last)return;
        recordedEnd=point.Ended;
        double age=(Stopwatch.GetTimestamp()-point.stamp)/(double)Stopwatch.Frequency;
        if(point.outside || age>15 || bytes<0 || handles<0){
            if(point.Ended && point.elapsed-last>45)missingBlocks++;
            return;
        }
        if(point.elapsed-last>45)missingBlocks++;
        if(readings==0)first=point.elapsed;
        last=point.elapsed;
        readings++;
        peak=Math.Max(peak,bytes);handlePeak=Math.Max(handlePeak,handles);
        if(dedicated>=0 && shared>=0 && shared<=long.MaxValue-dedicated){
            gpuReadings++;
            gpuPeak=Math.Max(gpuPeak,dedicated+shared);
        }
        if(point.stableVisible){
            if(visibleReadings==0)firstVisible=bytes;
            lastVisible=bytes;visibleReadings++;
        }
    }
    static string Value(double value){return value.ToString("0.###",CultureInfo.InvariantCulture);}
    static string MiB(long value){return value<0?"null":Value(value/1048576.0);}
    internal string Report(Sample point){
        bool complete=point.Ended && readings>0 && missingBlocks==0 && first<=45 && Day-last<=45;
        return "{\"schema\":1,\"startedUtc\":\""+started+"\",\"elapsedSeconds\":"+Value(point.elapsed)+
            ",\"periodEnded\":"+(point.Ended?"true":"false")+
            ",\"continuousVisibleCoverage\":"+(point.Ended && point.visible>=Day && point.sliver==0 && point.throttled==0 && point.unknown==0 && point.noFrame==0 && point.gaps==0?"true":"false")+
            ",\"processCoverageWithin45s\":"+(complete?"true":"false")+
            ",\"gpuEveryProcessSample\":"+(complete && gpuReadings==readings?"true":"false")+
            ",\"visibleWithFramesSeconds\":"+Value(point.visible)+
            ",\"sliverWithFramesSeconds\":"+Value(point.sliver)+
            ",\"throttledWithFramesSeconds\":"+Value(point.throttled)+
            ",\"observedFrames\":"+Value(point.frames)+
            ",\"visibleNoFrameSeconds\":"+Value(point.noFrame)+
            ",\"pausedSeconds\":"+Value(point.paused)+
            ",\"saverSeconds\":"+Value(point.saver)+
            ",\"sleepSeconds\":"+Value(point.sleep)+
            ",\"loadingSeconds\":"+Value(point.loading)+
            ",\"unknownOrTransitionSeconds\":"+Value(point.unknown)+
            ",\"clockGaps\":"+Value(point.gaps)+
            ",\"longestGapSeconds\":"+Value(point.longestGap)+
            ",\"resourceSamples\":"+Value(readings)+
            ",\"firstResourceSeconds\":"+(readings>0?Value(first):"null")+
            ",\"lastResourceSeconds\":"+(readings>0?Value(last):"null")+
            ",\"resourceGapsOver45s\":"+Value(missingBlocks)+
            ",\"visibleResourceSamples\":"+Value(visibleReadings)+
            ",\"visiblePrivateFirstMiB\":"+MiB(firstVisible)+
            ",\"visiblePrivateLastMiB\":"+MiB(lastVisible)+
            ",\"privatePeakMiB\":"+MiB(peak)+
            ",\"handlesPeak\":"+(readings>0?Value(handlePeak):"null")+
            ",\"gpuAvailableSamples\":"+Value(gpuReadings)+
            ",\"gpuCombinedPeakMiB\":"+MiB(gpuPeak)+"}";
    }
    internal void Save(string csv,Sample point){
        if(savedEnd || (!point.Ended && point.elapsed<nextSave))return;
        string path=Path.ChangeExtension(csv,"24h.json"),pending=path+".tmp";
        // The application has a single diagnostic writer. Never append to
        // the summary or truncate the previous complete copy on failure.
        File.WriteAllText(pending,Report(point),new UTF8Encoding(false));
        if(File.Exists(path))File.Replace(pending,path,nextSave==0?Path.ChangeExtension(csv,"24h.previous.json"):null);
        else File.Move(pending,path);
        nextSave=point.elapsed+300;savedEnd=point.Ended;
    }
}
