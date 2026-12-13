"""Noise functions shared by skydeck.py."""
import numpy as np
def clamp(x):return np.clip(x,0,1)
def ramp(a,b,x):
 s=clamp((x-a)/(b-a));return s*s*(3-2*s)
def mix(a,b,t):return np.array(a)+(np.array(b)-np.array(a))*t[...,None]
def fn(x,y,s,t,seed):
 # continuous value noise on cylindrical parameter space
 z=np.random.default_rng(seed).standard_normal((256,1024),dtype=np.float32)
 u,v=x/s+23.58,y/t+11.63
 i,j=np.floor(u).astype(np.int32),np.floor(v).astype(np.int32)
 a,b=ramp(0,1,u-i),ramp(0,1,v-j)
 return (((1-a)*z[j%256,i%1024]+a*z[j%256,(i+1)%1024])*(1-b)+
         ((1-a)*z[(j+1)%256,i%1024]+a*z[(j+1)%256,(i+1)%1024])*b).astype('f')
