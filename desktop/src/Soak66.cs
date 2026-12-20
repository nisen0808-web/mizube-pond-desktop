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
        internal int segment,slowFrames,freezes;
        internal double slowestMs,lastSlow,longestFreeze,lastFreeze;
        internal bool cadenceEligible;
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
    int pendingSlow;
    double pendingMs,pendingAt,noFrameRun;
    bool interrupted,rateEligible;
    // Collate long frame intervals on the STA, confirming both ends against
    // the next poll. Suspend, power, rate or mode changes discard the interval.
    internal void LongFrame67(double now,double ms){
        if(sample.Ended || !rateEligible || interrupted || prior!=Active ||
           !(ms>=500 && ms<=3000 && now<=Deadline && now>=previous))return;
        pendingSlow++;
        pendingMs=Math.Max(ms,pendingMs);
        pendingAt=now-start;
    }
    internal void ResetCadence67(){rateEligible=false;}
    internal void Interrupt67(){interrupted=true;}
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
    internal void Observe(double now,string status,int frames,double fps=60){
        if(sample.Ended){sample.outside=true;return;}
        if(now<previous || double.IsNaN(now) || double.IsInfinity(now))return;
        double elapsed=Math.Min(Day,now-start),dt=elapsed-sample.elapsed;
        int kind=Kind(status);
        bool gap=now-previous>(prior==Sleep?7.5:3);
        sample.outside=now-start>Day;
        sample.stableVisible=false;
        bool active=kind==Active && prior==Active && !gap && !interrupted &&
                    frames>=previousFrames && dt>0;
        bool measure=active && rateEligible && fps>=5 && !sample.outside;
        if(measure){
            sample.cadenceEligible=true;
            if(pendingSlow>0 && frames>previousFrames){
                sample.slowFrames+=pendingSlow;
                sample.slowestMs=Math.Max(sample.slowestMs,pendingMs);
                sample.lastSlow=pendingAt;
            }
        }
        if(measure && frames==previousFrames){
            if(noFrameRun<2 && noFrameRun+dt>=2){
                sample.freezes++;
                sample.lastFreeze=Math.Max(0,sample.elapsed-noFrameRun);
            }
            noFrameRun+=dt;
            sample.longestFreeze=Math.Max(sample.longestFreeze,noFrameRun);
        }else noFrameRun=0;
        // Even a very short break inside a CSV interval ends the previous
        // resource baseline. A sample from after a reload is not comparable.
        if(!active || frames==previousFrames)sample.segment++;
        pendingSlow=0;pendingMs=pendingAt=0;interrupted=false;rateEligible=fps>=5;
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
    int dxgiReadings;
    long dxgiPeak=-1;
    // Require a continuous run in the same mode, resolution and visibility.
    // The first two minutes set high-water baselines. Confirm only after five
    // minutes with at least three successive raised samples spanning a minute.
    // These are observations of retained growth, never a leak diagnosis.
    struct Rise {
        long baseline;
        double since;
        int raised;
        internal int episodes;
        internal double lastAt;
        internal void Reset(){baseline=-1;raised=0;}
        internal void Add(long value,long threshold,double now,double age){
            if(age<=120)baseline=Math.Max(baseline,value);
            if(baseline<0 || value-baseline<threshold){raised=0;return;}
            if(raised==0)since=now;
            if(raised<3)raised++;
            if(raised==3 && now-since>=60 && age>=300){
                raised=4;episodes++;lastAt=now;
            }
        }
    }
    Rise memory,objects;
    // Compare dedicated with dedicated, or local with local. A missing
    // sample, a new adapter or a different API starts a new baseline.
    Rise video68;
    int videoSource68;
    object videoAdapter68;
    double videoStart68;
    bool videoTracked68;
    int segment=-1;
    double runStart;
    bool tracked;
    internal void Record(Sample point,long bytes,int handles,long dedicated,long shared,
                         long local=-1,long nonLocal=-1,object adapter68=null,bool sameAdapter68=true){
        if(recordedEnd || point.elapsed<=last)return;
        recordedEnd=point.Ended;
        double age=(Stopwatch.GetTimestamp()-point.stamp)/(double)Stopwatch.Frequency;
        if(point.outside || age>15 || bytes<0 || handles<0){
            segment=-1;
            if(point.Ended && point.elapsed-last>45)missingBlocks++;
            return;
        }
        if(point.elapsed-last>45){missingBlocks++;segment=-1;}
        if(readings==0)first=point.elapsed;
        last=point.elapsed;
        readings++;
        peak=Math.Max(peak,bytes);handlePeak=Math.Max(handlePeak,handles);
        int source68=0;
        if(dedicated>=0 && shared>=0 && shared<=long.MaxValue-dedicated){
            gpuReadings++;source68=1;
            gpuPeak=Math.Max(gpuPeak,dedicated+shared);
        }else if(local>=0 && nonLocal>=0 && nonLocal<=long.MaxValue-local){
            dxgiReadings++;source68=2;
            dxgiPeak=Math.Max(dxgiPeak,local+nonLocal);
        }
        if(!point.stableVisible)segment=-1;
        else{
            if(!sameAdapter68)source68=0;
            if(segment!=point.segment || source68!=videoSource68 || adapter68!=videoAdapter68){
                video68.Reset();
                videoSource68=source68;videoAdapter68=adapter68;videoStart68=point.elapsed;
            }
            if(source68!=0){
                double age68=point.elapsed-videoStart68;
                if(age68>=300)videoTracked68=true;
                video68.Add(source68==1?dedicated:local,128L*1048576,point.elapsed,age68);
            }
            if(segment!=point.segment){
                segment=point.segment;runStart=point.elapsed;
                memory.Reset();objects.Reset();
            }
            double ageSeconds=point.elapsed-runStart;
            if(ageSeconds>=300)tracked=true;
            memory.Add(bytes,128L*1048576,point.elapsed,ageSeconds);
            objects.Add(handles,128,point.elapsed,ageSeconds);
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
            ",\"gpuCombinedPeakMiB\":"+MiB(gpuPeak)+
            ",\"dxgiFallbackSamples\":"+Value(dxgiReadings)+
            ",\"dxgiCombinedPeakMiB\":"+MiB(dxgiPeak)+
            ",\"visibleFrameGaps500ms\":"+(point.cadenceEligible?Value(point.slowFrames):"null")+
            ",\"longestVisibleGapOverThresholdMs\":"+(point.slowFrames>0?Value(point.slowestMs):"null")+
            ",\"lastGap500msAtSeconds\":"+(point.slowFrames>0?Value(point.lastSlow):"null")+
            ",\"visibleNoFrameRuns2s\":"+(point.cadenceEligible?Value(point.freezes):"null")+
            ",\"longestVisibleNoFrameSeconds\":"+(point.cadenceEligible?Value(point.longestFreeze):"null")+
            ",\"lastNoFrameRunStartSeconds\":"+(point.freezes>0?Value(point.lastFreeze):"null")+
            ",\"privateGrowthRuns128MiB\":"+(tracked?Value(memory.episodes):"null")+
            ",\"lastPrivateGrowthSeconds\":"+(memory.episodes>0?Value(memory.lastAt):"null")+
            ",\"videoGrowthRuns128MiB\":"+(videoTracked68?Value(video68.episodes):"null")+
            ",\"lastVideoGrowthSeconds\":"+(video68.episodes>0?Value(video68.lastAt):"null")+
            ",\"handleGrowthRuns128\":"+(tracked?Value(objects.episodes):"null")+
            ",\"lastHandleGrowthSeconds\":"+(objects.episodes>0?Value(objects.lastAt):"null")+"}";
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
