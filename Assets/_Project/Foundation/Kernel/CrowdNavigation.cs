using System;
namespace WorldFoundation
{
    public enum NavigationStatus { Idle, Moving, Waiting, Unreachable, Yielding }
    [Serializable] public sealed class NavigationGrid
    {
        public int Width,Height;public double OriginX,OriginZ,CellSize=1,AgentRadius=.4;
        public byte[] Edges;public float[] Elevations;public ushort[] CellOwnerResident;
        public bool[] IsFaunaBlocked;
        public int Count=>Width*Height;
        public static readonly int[] DX={1,0,-1,0,1,-1,-1,1}, DZ={0,1,0,-1,1,1,-1,-1};
        public int Cell(double x,double z){int cx=(int)Math.Round((x-OriginX)/CellSize),cz=(int)Math.Round((z-OriginZ)/CellSize);return cx<0||cz<0||cx>=Width||cz>=Height?-1:cz*Width+cx;}
        public double X(int cell)=>OriginX+(cell%Width)*CellSize;
        public double Z(int cell)=>OriginZ+(cell/Width)*CellSize;
        public int Neighbor(int cell,int direction){int x=cell%Width+DX[direction],z=cell/Width+DZ[direction];return x<0||z<0||x>=Width||z>=Height?-1:z*Width+x;}
        public bool ValidCell(int cell)=>cell>=0&&cell<Count&&Edges[cell]!=0;
        public bool IsFaunaPassable(int cell)=>ValidCell(cell)&&(IsFaunaBlocked==null||!IsFaunaBlocked[cell]);
        public void SetSettlementFaunaBarrier(double centerX,double centerZ,double radius)
        {
            if(IsFaunaBlocked==null||IsFaunaBlocked.Length!=Count)IsFaunaBlocked=new bool[Count];
            double rSq=radius*radius;
            for(int i=0;i<Count;i++)
            {
                double dx=X(i)-centerX,dz=Z(i)-centerZ;
                if(dx*dx+dz*dz<=rSq)IsFaunaBlocked[i]=true;
            }
        }
        public NavigationGrid Copy()=>new NavigationGrid{Width=Width,Height=Height,OriginX=OriginX,OriginZ=OriginZ,CellSize=CellSize,AgentRadius=AgentRadius,Edges=(byte[])Edges.Clone(),Elevations=(float[])Elevations.Clone(),CellOwnerResident=CellOwnerResident!=null?(ushort[])CellOwnerResident.Clone():null,IsFaunaBlocked=IsFaunaBlocked!=null?(bool[])IsFaunaBlocked.Clone():null};
        public string Validate()
        {
            if(Width<2||Height<2||Width>512||Height>512||!SurvivorTraits.Range(CellSize,.25,5)||!SurvivorTraits.Range(AgentRadius,.1,CellSize*.49)||!SurvivorTraits.Range(OriginX,-100000,100000)||!SurvivorTraits.Range(OriginZ,-100000,100000)||Edges==null||Edges.Length!=Count||Elevations==null||Elevations.Length!=Count)return "Invalid navigation grid. Bake navigation before playing.";
            if(CellOwnerResident==null||CellOwnerResident.Length!=Count)CellOwnerResident=new ushort[Count];
            if(IsFaunaBlocked==null||IsFaunaBlocked.Length!=Count)IsFaunaBlocked=new bool[Count];
            for(int i=0;i<Count;i++)for(int d=0;d<8;d++)if((Edges[i]&(1<<d))!=0){int n=Neighbor(i,d);if(n<0||!ValidCell(n))return "Navigation edge leaves its walkable grid.";}
            return null;
        }
        public static NavigationGrid Open(int width,int height,double cell=1,double x=-32,double z=-32)
        {
            var g=new NavigationGrid{Width=width,Height=height,CellSize=cell,OriginX=x,OriginZ=z,Edges=new byte[width*height],Elevations=new float[width*height],CellOwnerResident=new ushort[width*height],IsFaunaBlocked=new bool[width*height]};
            for(int i=0;i<g.Count;i++)for(int d=0;d<8;d++)if(g.Neighbor(i,d)>=0)g.Edges[i]|=(byte)(1<<d);return g;
        }
    }
    [Serializable] public sealed class NavigationAgentSave
    {
        public int[] Path;public int Cursor,Goal=-1;public double WaitSeconds;public NavigationStatus Status;
    }
    [Serializable] public sealed class NavigationVillageSave
    {
        public string VillageId;public NavigationAgentSave[] Agents;
    }
    // Deterministic A* with trip reservations. Everyone shares the same movement clock, including unloaded villages.
    public sealed class CrowdNavigation
    {
        sealed class Agent {public int[] Path;public int Length,Cursor,Goal=-1;public double Wait;public NavigationStatus Status;}
        readonly NavigationGrid grid;Agent[] agents;
        public NavigationGrid Grid => grid;
        readonly double[] costs;readonly int[] parent,heap,heapIndex,blocked,searchStamp;readonly byte[] closed;
        int heapCount,searchGoal,searchGeneration;
        readonly int[] components;
        public long CrowdSearches,StaticSearches,ExpandedNodes;
        public bool HasConnectivityCache=>components!=null;
        public void EnsureCapacity(int count)
        {
            if (count <= agents.Length) return;
            int newCap = Math.Max(count, agents.Length + 16);
            var newAgents = new Agent[newCap];
            Array.Copy(agents, newAgents, agents.Length);
            for (int i = agents.Length; i < newCap; i++)
                newAgents[i] = new Agent { Path = new int[Math.Min(512, grid.Count)] };
            agents = newAgents;
        }
        public CrowdNavigation(NavigationGrid grid,int count)
        {
            string error=grid?.Validate()??(grid==null?"Missing navigation grid.":null);if(error!=null)throw new ArgumentException(error);
            this.grid=grid;agents=new Agent[count];for(int i=0;i<count;i++)agents[i]=new Agent{Path=new int[Math.Min(512,grid.Count)]};
            costs=new double[grid.Count];parent=new int[grid.Count];heap=new int[grid.Count];heapIndex=new int[grid.Count];blocked=new int[grid.Count];closed=new byte[grid.Count];searchStamp=new int[grid.Count];
            // Baked walking surfaces are reciprocal. Cache connectivity once rather than searching the entire terrain when a crowd blocks a doorway.
            bool reciprocal=true;for(int c=0;c<grid.Count&&reciprocal;c++)for(int d=0;d<8;d++)if((grid.Edges[c]&(1<<d))!=0){int other=grid.Neighbor(c,d);bool reverse=false;for(int r=0;r<8;r++)if((grid.Edges[other]&(1<<r))!=0&&grid.Neighbor(other,r)==c){reverse=true;break;}if(!reverse){reciprocal=false;break;}}
            if(reciprocal){components=new int[grid.Count];int id=0;for(int c=0;c<grid.Count;c++)if(grid.ValidCell(c)&&components[c]==0){id++;int read=0,write=1;heap[0]=c;components[c]=id;while(read<write){int node=heap[read++];for(int d=0;d<8;d++)if((grid.Edges[node]&(1<<d))!=0){int n=grid.Neighbor(node,d);if(components[n]==0){components[n]=id;heap[write++]=n;}}}}}
        }
        public NavigationStatus Status(int index)=>agents[index].Status;
        public bool HasPath(int index)=>agents[index].Cursor<agents[index].Length;
        void Occupancy(int self,SurvivorState[] states)
        {
            Array.Clear(blocked,0,blocked.Length);
            for(int p=0;p<agents.Length;p++)if(p!=self)
            {
                if(p<states.Length&&(!states[p].Alive||states[p].Departed||states[p].IsUnconscious))continue;
                int cell=p<states.Length?grid.Cell(states[p].X,states[p].Z):-1;
                if(cell>=0)blocked[cell]=1;
                var a=agents[p];
                int horizon=Math.Min(a.Cursor+3,a.Length);
                for(int n=a.Cursor;n<horizon;n++)blocked[a.Path[n]]=1;
            }
        }
        double Score(int cell){double dx=Math.Abs(grid.X(cell)-grid.X(searchGoal)),dz=Math.Abs(grid.Z(cell)-grid.Z(searchGoal));return costs[cell]+Math.Max(dx,dz)+.4142135623730951*Math.Min(dx,dz);}
        bool Less(int a,int b){double x=Score(a),y=Score(b);return x<y-1e-9||Math.Abs(x-y)<=1e-9&&(costs[a]>costs[b]||costs[a]==costs[b]&&a<b);}
        void Swap(int a,int b){int t=heap[a];heap[a]=heap[b];heap[b]=t;heapIndex[heap[a]]=a;heapIndex[heap[b]]=b;}
        void Up(int at){while(at>0){int p=(at-1)/2;if(!Less(heap[at],heap[p]))break;Swap(at,p);at=p;}}
        int Pop(){int result=heap[0];heapIndex[result]=-1;heapCount--;if(heapCount>0){heap[0]=heap[heapCount];heapIndex[heap[0]]=0;int at=0;while(true){int l=at*2+1;if(l>=heapCount)break;int r=l+1,b=r<heapCount&&Less(heap[r],heap[l])?r:l;if(!Less(heap[b],heap[at]))break;Swap(b,at);at=b;}}return result;}
        bool Search(Agent a,int start,int goal,bool respectCrowd,bool buildStaticPath=false)
        {
            if(respectCrowd)CrowdSearches++;else StaticSearches++;
            a.Length=0;a.Cursor=0;if(!grid.ValidCell(start)||!grid.ValidCell(goal)||respectCrowd&&blocked[goal]!=0)return false;
            if(searchGeneration==int.MaxValue){Array.Clear(searchStamp,0,searchStamp.Length);searchGeneration=0;}searchGeneration++;Touch(start);
            searchGoal=goal;heapCount=1;heap[0]=start;heapIndex[start]=0;costs[start]=0;int expanded=0;
            while(heapCount>0)
            {
                int cell=Pop();ExpandedNodes++;if(cell==goal)
                {
                    if(!respectCrowd&&!buildStaticPath)return true;
                    for(int n=goal;n!=start;n=parent[n]){if(a.Length==a.Path.Length)Array.Resize(ref a.Path,Math.Min(grid.Count,a.Path.Length*2));a.Path[a.Length++]=n;}
                    Array.Reverse(a.Path,0,a.Length);return true;
                }
                // An inconclusive crowded search waits and retries; it is never labelled statically unreachable.
                if(respectCrowd&&++expanded>512)return false;
                closed[cell]=1;
                for(int d=0;d<8;d++)
                {
                    if((grid.Edges[cell]&(1<<d))==0)continue;int next=grid.Neighbor(cell,d);Touch(next);if(closed[next]!=0||respectCrowd&&blocked[next]!=0)continue;
                    // Reservations also guard diagonal crossing corners.
                    if(d>=4&&respectCrowd){int sideX=cell+NavigationGrid.DX[d],sideZ=cell+NavigationGrid.DZ[d]*grid.Width;if(blocked[sideX]!=0||blocked[sideZ]!=0)continue;}
                    double rise=grid.Elevations[next]-grid.Elevations[cell];double cost=costs[cell]+Math.Sqrt(grid.CellSize*grid.CellSize*(d>=4?2:1)+rise*rise);
                    if(cost>=costs[next])continue;costs[next]=cost;parent[next]=cell;
                    if(heapIndex[next]<0){heapIndex[next]=heapCount;heap[heapCount++]=next;}Up(heapIndex[next]);
                }
            }
            return false;
        }
        void Touch(int cell){if(searchStamp[cell]==searchGeneration)return;searchStamp[cell]=searchGeneration;costs[cell]=double.PositiveInfinity;parent[cell]=-1;heapIndex[cell]=-1;closed[cell]=0;}
        public void Cancel(int index){var a=agents[index];a.Length=a.Cursor=0;a.Goal=-1;a.Wait=0;a.Status=NavigationStatus.Idle;}
        bool FreeSweep(int self,double ax,double az,double bx,double bz,SurvivorState[] states)
        {
            double dx=bx-ax,dz=bz-az,len=dx*dx+dz*dz,min=grid.AgentRadius*2+.02,minSq=min*min-1e-9;
            double bound=min+Math.Max(Math.Abs(dx),Math.Abs(dz))+0.05;
            for(int i=0;i<states.Length;i++)if(i!=self)
            {
                if(!states[i].Alive||states[i].Departed||states[i].IsUnconscious)continue;
                double d0x=ax-states[i].X,d0z=az-states[i].Z;
                if(Math.Abs(d0x)>bound||Math.Abs(d0z)>bound)continue;
                double d0Sq=d0x*d0x+d0z*d0z;
                if(d0Sq<minSq)
                {
                    double d1x=bx-states[i].X,d1z=bz-states[i].Z;
                    if(d0x*dx+d0z*dz<-1e-9||d1x*d1x+d1z*d1z<d0Sq-1e-9)return false;
                    continue;
                }
                double t=len<=1e-14?0:Math.Max(0,Math.Min(1,(-d0x*dx-d0z*dz)/len));
                double x=ax+t*dx-states[i].X,z=az+t*dz-states[i].Z;
                if(x*x+z*z<minSq)return false;
            }
            return true;
        }
        public bool Move(int index,int goal,double speed,double seconds,SurvivorState[] states)
        {
            var a=agents[index];var s=states[index];int start=grid.Cell(s.X,s.Z);
            if(a.Goal!=goal){a.Length=a.Cursor=0;a.Goal=goal;a.Wait=0;}
            if(!grid.ValidCell(goal)){a.Status=NavigationStatus.Unreachable;return false;}
            if(Math.Abs(s.X-grid.X(goal))+Math.Abs(s.Z-grid.Z(goal))<1e-7){a.Status=NavigationStatus.Idle;return true;}
            if(a.Cursor>=a.Length)
            {
                if(a.Wait>0){a.Wait=Math.Max(0,a.Wait-seconds);a.Status=NavigationStatus.Waiting;return false;}
                Occupancy(index,states);
                // Return to the current node centre before replanning after a swept collision.
                if(Math.Abs(s.X-grid.X(start))+Math.Abs(s.Z-grid.Z(start))>1e-7&&FreeSweep(index,s.X,s.Z,grid.X(start),grid.Z(start),states)){a.Path[0]=start;a.Length=1;a.Cursor=0;}
                else if(!Search(a,start,goal,true))
                {
                    bool reachable=components!=null?components[start]==components[goal]:Search(a,start,goal,false);a.Length=a.Cursor=0;a.Status=reachable?NavigationStatus.Waiting:NavigationStatus.Unreachable;a.Wait=5;
                    // Give way only when this actor physically occupies another actor's requested destination.
                    if(reachable)for(int other=0;other<agents.Length;other++)if(other!=index&&agents[other].Goal==start)
                    {
                        for(int d=0;d<8;d++){if((grid.Edges[start]&(1<<d))==0)continue;int candidate=grid.Neighbor(start,d);if(blocked[candidate]!=0||candidate==goal||!FreeSweep(index,s.X,s.Z,grid.X(candidate),grid.Z(candidate),states))continue;a.Path[0]=candidate;a.Length=1;a.Status=NavigationStatus.Yielding;a.Wait=0;break;}if(a.Length>0)break;
                    }
                    // A crowded-search budget must not make a valid maze permanently unreachable. Fall back to a static route; swept body checks still stop every collision at runtime.
                    if(a.Length==0&&reachable)Search(a,start,goal,false,true);
                    if(a.Length==0)return false;
                }
            }
            double remaining=speed*seconds;
            while(remaining>1e-9&&a.Cursor<a.Length)
            {
                int next=a.Path[a.Cursor];double dx=grid.X(next)-s.X,dz=grid.Z(next)-s.Z,dy=grid.Elevations[next]-s.Y,length=Math.Sqrt(dx*dx+dz*dz+dy*dy);
                if(length<1e-8){a.Cursor++;continue;}double step=Math.Min(remaining,length),nx=s.X+dx/length*step,nz=s.Z+dz/length*step;
                if(!FreeSweep(index,s.X,s.Z,nx,nz,states)){a.Length=a.Cursor=0;a.Wait=0.4+(index%5)*0.25;a.Status=NavigationStatus.Waiting;return false;}
                s.X=nx;s.Y+=dy/length*step;s.Z=nz;remaining-=step;a.Status=NavigationStatus.Moving;if(step>=length-1e-9)a.Cursor++;
            }
            return Math.Abs(s.X-grid.X(goal))+Math.Abs(s.Z-grid.Z(goal))<1e-7;
        }
        public NavigationAgentSave[] Capture()
        {
            var result=new NavigationAgentSave[agents.Length];for(int i=0;i<agents.Length;i++){var a=agents[i];var path=new int[a.Length];Array.Copy(a.Path,path,a.Length);result[i]=new NavigationAgentSave{Path=path,Cursor=a.Cursor,Goal=a.Goal,WaitSeconds=a.Wait,Status=a.Status};}return result;
        }
        public void Validate(NavigationAgentSave[] save)
        {
            if(save==null||save.Length>agents.Length||(agents.Length<=8&&save.Length!=agents.Length)||(agents.Length>8&&save.Length<agents.Length-8))throw new ArgumentException("Navigation save count mismatch.");
            foreach(var a in save){if(a==null||a.Path==null||a.Path.Length>grid.Count||a.Cursor<0||a.Cursor>a.Path.Length||a.Goal< -1||a.Goal>=grid.Count||!SurvivorTraits.Range(a.WaitSeconds,0,10)||!Enum.IsDefined(typeof(NavigationStatus),a.Status))throw new ArgumentException("Invalid navigation save.");for(int n=0;n<a.Path.Length;n++){if(!grid.ValidCell(a.Path[n]))throw new ArgumentException("Saved path crosses an obstacle.");if(n>0){bool edge=false;for(int d=0;d<8;d++)if((grid.Edges[a.Path[n-1]]&(1<<d))!=0&&grid.Neighbor(a.Path[n-1],d)==a.Path[n])edge=true;if(!edge)throw new ArgumentException("Disconnected saved path.");}}}
        }
        public void Restore(NavigationAgentSave[] save){Validate(save);int restoreCount=Math.Min(agents.Length,save.Length);for(int i=0;i<restoreCount;i++){var a=agents[i];var s=save[i];a.Length=s.Path.Length;if(a.Path.Length<a.Length)Array.Resize(ref a.Path,a.Length);Array.Copy(s.Path,a.Path,a.Length);a.Cursor=s.Cursor;a.Goal=s.Goal;a.Wait=s.WaitSeconds;a.Status=s.Status;}for(int i=restoreCount;i<agents.Length;i++){Cancel(i);}}
    }
}



namespace WorldFoundation
{
    // Bounded, allocation-free presentation history; never serialized or used by game logic.
    public sealed class MotionTrail
    {
        struct Point { public double Time,X,Y,Z; }
        readonly Point[] points=new Point[256];int first,count;
        public void Clear(){first=count=0;}
        public void Add(double time,double x,double y,double z)
        {
            if(count>0){int last=(first+count-1)%points.Length;if(time<points[last].Time)Clear();else if(time==points[last].Time){points[last]=new Point{Time=time,X=x,Y=y,Z=z};return;}}
            if(count==points.Length){first=(first+1)%points.Length;count--;}
            points[(first+count++)%points.Length]=new Point{Time=time,X=x,Y=y,Z=z};
        }
        public bool Sample(double time,out double x,out double y,out double z)
        {
            x=y=z=0;if(count==0)return false;
            while(count>1&&points[(first+1)%points.Length].Time<=time){first=(first+1)%points.Length;count--;}
            var a=points[first];var b=count>1?points[(first+1)%points.Length]:a;
            double t=b.Time>a.Time?System.Math.Max(0,System.Math.Min(1,(time-a.Time)/(b.Time-a.Time))):0;
            x=a.X+(b.X-a.X)*t;y=a.Y+(b.Y-a.Y)*t;z=a.Z+(b.Z-a.Z)*t;return true;
        }
    }
}
