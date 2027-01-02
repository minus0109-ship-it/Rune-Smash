using System;

namespace RuneSmash.Game {
    // How a standing building carries its own weight. Every wall panel and floor is a rigid block,
    // every joint a small elastic patch between two blocks (a rigid body spring model). Solving for
    // rest gives the force in each joint, and from that how close the joint is to giving way.
    // Metres, kilonewtons, kilopascals. No engine types, so it can run off the main thread.
    public sealed class Statics {
        public enum Sort { Bed, Side, Bearing, Span, Cast, Tie, Ashlar }
        public struct Block { public double x,y,z,weight,outX,outZ; public bool fixedDown; }
        public struct Joint {
            public int a,b;                    // b lies on, or is fixed to, a
            public double x,y,z;
            public double wx,wy,wz,dx,dy,dz;   // full width and depth of the face, as vectors
            public double solid;               // share of the face that is there
            public double left;                // share of its strength that is left
            public Sort sort;
        }
        // Old brickwork in weak lime mortar, and floors of joists built into it.
        public const double Lean=.02;          // share of the weight taken to push outward: no wall is quite plumb
        const double Brick=1.1e6, Shear=.4;    // kPa per metre of block, and sideways against straight
        const double Crush=3000, Pull=70, Bond=160, Rub=.55;
        const double ToothPull=50, ToothShear=70;
        const double Hewn=3;                   // squared stone in good mortar, against old brick: so many times as strong
        // Per metre of floor edge: what it can hang on a wall, hold a wall back with, and bend.
        const double EdgeHold=84, EdgeTie=20, EdgeBend=14, SpanHold=70, SpanTie=70, SpanBend=46;

        // Concrete of the sixties with its steel: columns on columns, slabs on columns.
        const double Cast=5e6, CastCrush=17000, Steel=3200, CastShear=1500, TieHold=5;

        public readonly Block[] blocks;
        public readonly Joint[] joints;
        public readonly double[] u;            // six a block: shift, then turn
        public readonly double[] use;          // a joint at 1 gives way
        public int rounds;
        public double miss;
        public bool sick;                      // no balance was found, as when something hangs on nothing
        readonly double[] ax,stiff;            // per joint: three axes; six stiffnesses
        readonly double[] size;                // width, depth
        public Statics(Block[] blocks,Joint[] joints,double[] guess=null){
            this.blocks=blocks;this.joints=joints;
            u=guess!=null&&guess.Length==blocks.Length*6?guess:new double[blocks.Length*6];
            use=new double[joints.Length];
            ax=new double[joints.Length*9];stiff=new double[joints.Length*6];size=new double[joints.Length*2];
            for(int i=0;i<joints.Length;i++){
                ref var j=ref joints[i];
                double w=Math.Max(.02,Math.Sqrt(j.wx*j.wx+j.wy*j.wy+j.wz*j.wz)),d=Math.Max(.02,Math.Sqrt(j.dx*j.dx+j.dy*j.dy+j.dz*j.dz));
                int k=i*9;
                double a=j.wx/w,b=j.wy/w,c=j.wz/w,e=j.dx/d,f=j.dy/d,g=j.dz/d;
                ax[k]=b*g-c*f;ax[k+1]=c*e-a*g;ax[k+2]=a*f-b*e;      // straight through the face
                ax[k+3]=a;ax[k+4]=b;ax[k+5]=c;ax[k+6]=e;ax[k+7]=f;ax[k+8]=g;
                size[i*2]=w;size[i*2+1]=d;
                int s=i*6;double area=w*d*j.solid;
                if(j.sort==Sort.Bed||j.sort==Sort.Side||j.sort==Sort.Cast||j.sort==Sort.Ashlar){
                    double n=j.sort==Sort.Cast?Cast:j.sort==Sort.Ashlar?Brick*Hewn:Brick*(j.sort==Sort.Side?.4:1);
                    stiff[s]=n*area;stiff[s+1]=stiff[s+2]=n*Shear*area;
                    stiff[s+3]=n*Shear*area*(w*w+d*d)/12;stiff[s+4]=n*area*d*d/12;stiff[s+5]=n*area*w*w/12;
                }else{
                    bool span=j.sort==Sort.Span;double edge=w*j.solid;
                    // The top of a wall that only fills a frame is kept from falling out, and carries nothing.
                    if(j.sort==Sort.Tie){stiff[s]=stiff[s+1]=edge*200;stiff[s+2]=edge*40;stiff[s+3]=stiff[s+4]=stiff[s+5]=edge;continue;}
                    stiff[s]=edge*(span?2e5:3e4);stiff[s+1]=edge*(span?1e5:3e4);stiff[s+2]=edge*(span?6e4:5e4);
                    stiff[s+3]=edge*w*w*4e3;stiff[s+4]=edge*(span?7e3:9e2);stiff[s+5]=edge*w*w*(span?1.2e4:2.5e3);
                }
            }
        }
        // Force and turning force that one block feels from the patch, for the given movement.
        void Push(double[] v,double[] f){
            Array.Clear(f,0,f.Length);
            for(int i=0;i<joints.Length;i++){
                ref var j=ref joints[i];
                int p=j.a*6,q=j.b*6,k=i*9,s=i*6;
                double rx=j.x-blocks[j.a].x,ry=j.y-blocks[j.a].y,rz=j.z-blocks[j.a].z,sx=j.x-blocks[j.b].x,sy=j.y-blocks[j.b].y,sz=j.z-blocks[j.b].z;
                double ex=v[q]+v[q+4]*sz-v[q+5]*sy-v[p]-v[p+4]*rz+v[p+5]*ry,
                    ey=v[q+1]+v[q+5]*sx-v[q+3]*sz-v[p+1]-v[p+5]*rx+v[p+3]*rz,
                    ez=v[q+2]+v[q+3]*sy-v[q+4]*sx-v[p+2]-v[p+3]*ry+v[p+4]*rx,
                    gx=v[q+3]-v[p+3],gy=v[q+4]-v[p+4],gz=v[q+5]-v[p+5];
                double fx=0,fy=0,fz=0,mx=0,my=0,mz=0;
                for(int a=0;a<3;a++){
                    double x=ax[k+a*3],y=ax[k+a*3+1],z=ax[k+a*3+2];
                    double n=stiff[s+a]*(ex*x+ey*y+ez*z),m=stiff[s+3+a]*(gx*x+gy*y+gz*z);
                    fx+=n*x;fy+=n*y;fz+=n*z;mx+=m*x;my+=m*y;mz+=m*z;
                }
                f[q]+=fx;f[q+1]+=fy;f[q+2]+=fz;f[q+3]+=mx+sy*fz-sz*fy;f[q+4]+=my+sz*fx-sx*fz;f[q+5]+=mz+sx*fy-sy*fx;
                f[p]-=fx;f[p+1]-=fy;f[p+2]-=fz;f[p+3]-=mx+ry*fz-rz*fy;f[p+4]-=my+rz*fx-rx*fz;f[p+5]-=mz+rx*fy-ry*fx;
            }
            for(int i=0;i<blocks.Length;i++)if(blocks[i].fixedDown)for(int k=0;k<6;k++)f[i*6+k]=0;
        }
        // The stiffness each block feels when its neighbours stay put, inverted: what steers the search.
        double[] Steer(){
            var d=new double[blocks.Length*36];
            var g=new double[18];
            for(int i=0;i<joints.Length;i++){
                ref var j=ref joints[i];
                for(int side=0;side<2;side++){
                    int b=side==0?j.a:j.b;
                    if(blocks[b].fixedDown)continue;
                    double rx=j.x-blocks[b].x,ry=j.y-blocks[b].y,rz=j.z-blocks[b].z;
                    for(int a=0;a<6;a++){
                        double x=ax[i*9+a%3*3],y=ax[i*9+a%3*3+1],z=ax[i*9+a%3*3+2],k=stiff[i*6+a];
                        if(a<3){g[0]=x;g[1]=y;g[2]=z;g[3]=ry*z-rz*y;g[4]=rz*x-rx*z;g[5]=rx*y-ry*x;}
                        else{g[0]=g[1]=g[2]=0;g[3]=x;g[4]=y;g[5]=z;}
                        for(int r=0;r<6;r++)for(int c=0;c<6;c++)d[b*36+r*6+c]+=k*g[r]*g[c];
                    }
                }
            }
            var w=new double[72];
            for(int b=0;b<blocks.Length;b++){
                if(blocks[b].fixedDown)continue;
                Array.Clear(w,0,72);
                for(int r=0;r<6;r++){for(int c=0;c<6;c++)w[r*12+c]=d[b*36+r*6+c];w[r*12+r]+=1e-3;w[r*12+6+r]=1;}
                for(int r=0;r<6;r++){
                    double lead=1/w[r*12+r];
                    for(int c=0;c<12;c++)w[r*12+c]*=lead;
                    for(int o=0;o<6;o++){
                        if(o==r)continue;
                        double by=w[o*12+r];
                        if(by!=0)for(int c=0;c<12;c++)w[o*12+c]-=by*w[r*12+c];
                    }
                }
                for(int r=0;r<6;r++)for(int c=0;c<6;c++)d[b*36+r*6+c]=w[r*12+6+c];
            }
            return d;
        }
        static double Dot(double[] a,double[] b){double s=0;for(int i=0;i<a.Length;i++)s+=a[i]*b[i];return s;}
        public void Solve(int most=1500,double near=2e-4){
            int n=u.Length;
            double[] r=new double[n],z=new double[n],p=new double[n],q=new double[n],load=new double[n];
            for(int i=0;i<blocks.Length;i++){
                if(blocks[i].fixedDown){for(int k=0;k<6;k++)u[i*6+k]=0;continue;}
                load[i*6+1]=-blocks[i].weight;load[i*6]=blocks[i].weight*Lean*blocks[i].outX;load[i*6+2]=blocks[i].weight*Lean*blocks[i].outZ;
            }
            var steer=Steer();var start=(double[])u.Clone();
            void Turn(double[] from,double[] to){
                for(int b=0;b<blocks.Length;b++)for(int i=0;i<6;i++){
                    double s=0;
                    if(!blocks[b].fixedDown)for(int c=0;c<6;c++)s+=steer[b*36+i*6+c]*from[b*6+c];
                    to[b*6+i]=s;
                }
            }
            Push(u,q);
            for(int i=0;i<n;i++)r[i]=load[i]-q[i];
            Turn(r,z);Array.Copy(z,p,n);
            double rz=Dot(r,z),goal=Math.Sqrt(Dot(load,load))*near,wild=1e6*(Math.Sqrt(Dot(r,r))+goal/near);
            for(rounds=0;rounds<most;rounds++){
                miss=Math.Sqrt(Dot(r,r));
                if(miss<=goal)break;
                if(!(miss<wild)){sick=true;Array.Copy(start,u,n);break;}
                Push(p,q);
                double pq=Dot(p,q);
                if(!(pq>0))break;
                double step=rz/pq;
                for(int i=0;i<n;i++){u[i]+=step*p[i];r[i]-=step*q[i];}
                Turn(r,z);
                double next=Dot(r,z),keep=next/rz;rz=next;
                for(int i=0;i<n;i++)p[i]=z[i]+keep*p[i];
            }
            for(int i=0;i<joints.Length;i++)use[i]=Use(i);
        }
        double Use(int i){
            ref var j=ref joints[i];
            int p=j.a*6,q=j.b*6,k=i*9,s=i*6;
            double rx=j.x-blocks[j.a].x,ry=j.y-blocks[j.a].y,rz=j.z-blocks[j.a].z,sx=j.x-blocks[j.b].x,sy=j.y-blocks[j.b].y,sz=j.z-blocks[j.b].z;
            double ex=u[q]+u[q+4]*sz-u[q+5]*sy-u[p]-u[p+4]*rz+u[p+5]*ry,ey=u[q+1]+u[q+5]*sx-u[q+3]*sz-u[p+1]-u[p+5]*rx+u[p+3]*rz,ez=u[q+2]+u[q+3]*sy-u[q+4]*sx-u[p+2]-u[p+3]*ry+u[p+4]*rx;
            double gx=u[q+3]-u[p+3],gy=u[q+4]-u[p+4],gz=u[q+5]-u[p+5];
            double F(int a)=>stiff[s+a]*(ex*ax[k+a*3]+ey*ax[k+a*3+1]+ez*ax[k+a*3+2]);
            double M(int a)=>Math.Abs(stiff[s+3+a]*(gx*ax[k+a*3]+gy*ax[k+a*3+1]+gz*ax[k+a*3+2]));
            double w=size[i*2],d=size[i*2+1],area=w*d*j.solid,left=Math.Max(.02,j.left);
            double f1=F(1),f2=F(2),slide=Math.Sqrt(f1*f1+f2*f2);
            if(j.sort==Sort.Tie)return Math.Min(9,Math.Max(Math.Abs(f2)/(w*left*TieHold),Math.Sqrt(F(0)*F(0)+f1*f1)/(w*left*TieHold)));
            if(j.sort==Sort.Cast){
                double away=ax[k]*(blocks[j.b].x-blocks[j.a].x)+ax[k+1]*(blocks[j.b].y-blocks[j.a].y)+ax[k+2]*(blocks[j.b].z-blocks[j.a].z);
                double press=F(0)*(away>0?-1:1),most=CastCrush*area*left,pressed=Math.Max(0,press),steel=Steel*area*left;
                // Steel takes the pull, and with the weight on it holds the joint against bending.
                double lever=.4*steel+.35*Math.Min(pressed,.4*most),bend=M(1)/(lever*d)+M(2)/(lever*w);
                double slip=slide/(CastShear*area*left+.6*pressed);
                return Math.Min(9,Math.Max(Math.Max(bend*.8+(press<0?-press/steel:.5*pressed/most),pressed/most),slip));
            }
            if(j.sort==Sort.Bed||j.sort==Sort.Side||j.sort==Sort.Ashlar){
                bool bed=j.sort!=Sort.Side;double k_=j.sort==Sort.Ashlar?Hewn:1;
                // Pressed together counts as positive. The face may point from either block to the other.
                double away=ax[k]*(blocks[j.b].x-blocks[j.a].x)+ax[k+1]*(blocks[j.b].y-blocks[j.a].y)+ax[k+2]*(blocks[j.b].z-blocks[j.a].z);
                double press=F(0)*(away>0?-1:1),glue=(bed?Pull:ToothPull)*k_*area*left,both=press+glue;
                if(both<=glue*.02)return 9;
                // Brickwork hardly hangs together: the force has to pass through the face.
                double e1=M(1)/both,e2=M(2)/both,u1=e1/(.47*d),u2=e2/(.47*w),tip=Math.Max(u1,u2);
                if(tip>=1)return Math.Min(9,tip);
                double squash=Math.Max(0,press)/(Crush*k_*left*j.solid*Math.Max(.04*w,w-2*Math.Max(0,M(2)/Math.Max(press,both*.3)))*Math.Max(.04*d,d-2*Math.Max(0,M(1)/Math.Max(press,both*.3))));
                double hold=(bed?Bond:ToothShear)*k_*area*left+Rub*Math.Max(0,press);
                return Math.Min(9,Math.Max(Math.Max(tip,squash),Math.Max(slide/hold,press<0?-press/glue:0)));
            }else{
                bool span=j.sort==Sort.Span;double edge=w*j.solid*left;
                // Width runs along the edge, depth stands upright.
                double hang=(Math.Abs(f2)+M(0)*4/w)/(edge*(span?SpanHold:EdgeHold)),pull=Math.Sqrt(F(0)*F(0)+f1*f1)/(edge*(span?SpanTie:EdgeTie));
                double bend=M(1)/(edge*(span?SpanBend:EdgeBend)),skew=M(2)/(edge*w*.25*(span?SpanTie:EdgeTie));
                return Math.Min(9,Math.Max(Math.Max(hang,pull),Math.Max(bend,skew)));
            }
        }
    }
}
