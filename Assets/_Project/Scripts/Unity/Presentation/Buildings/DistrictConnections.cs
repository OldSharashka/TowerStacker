using System.Collections.Generic;
using UnityEngine;
using Tower.Core;

namespace Tower.Unity.View
{
    internal sealed partial class DistrictRoofs
    {
        readonly List<Vector3> ports = new(16);
        readonly bool[,] features = new bool[Tower.Core.Board.CellCount,4];
        const int Walk = 0xEAD5B7, Bank = 0x40775E;
        const float LaneTop = .036f;

        // A change can affect a diagonal corner and the focal point on a longer
        // frontage. Mark those lots explicitly; never rebuild the entire planet.
        void RefreshArea(int id)
        {
            ulong dirty = 1UL << id;
            for (int i=0; i<4; i++)
            {
                int a = adjacent[id,i];
                dirty |= 1UL << a;
                dirty |= 1UL << adjacent[a,(opposite[id,i]+1)&3];
                dirty |= 1UL << adjacent[a,(opposite[id,i]+3)&3];
            }
            for (int a=0; a<types.Length; a++)
            {
                if (types[a]==0) continue;
                for (int d=0; d<4; d++)
                {
                    int b = adjacent[a,d];
                    if (b<a || types[b]==0) continue;
                    bool visible = types[a]!=types[b] && Landmark(a,d);
                    if (visible==features[a,d]) continue;
                    features[a,d] = features[b,opposite[a,d]] = visible;
                    dirty |= (1UL<<a) | (1UL<<b);
                }
            }
            for (int i=0; i<types.Length; i++)
                if (types[i]!=0 && (dirty & (1UL<<i))!=0) Rebuild(i);
        }

        // Follow the same pair of districts along a straight boundary, even if
        // the next cells use different face axes. A cube tip has no continuation.
        bool Continue(int a, int d, int sign, out int next, out int side)
        {
            int b = adjacent[a,d], step = (d+sign)&3;
            next = adjacent[a,step];
            side = (opposite[a,step]+sign)&3;
            int other = adjacent[b,(opposite[a,d]-sign)&3];
            return other!=next && adjacent[next,side]==other &&
                   LayoutType(next)==LayoutType(a) && LayoutType(other)==LayoutType(b);
        }

        bool Landmark(int a, int edge)
        {
            int key = Mathf.Min(a,adjacent[a,edge]);
            int length = 1, left = 0;
            for (int sign=-1; sign<=1; sign+=2)
            {
                int here=a, dir=edge;
                while (Continue(here,dir,sign,out int next,out int side))
                {
                    // A closed belt has no centre. Use one stable owner.
                    if (next==a) return key==Mathf.Min(a,adjacent[a,edge]);
                    here=next; dir=side;
                    key = Mathf.Min(key,Mathf.Min(here,adjacent[here,dir]));
                    if (sign<0) left++;
                    if (++length>types.Length) return false;
                }
            }
            if (length%2==1) return left==length/2;
            // For an even run, tie-break between the middle two by cell ID.
            if (left!=length/2 && left!=length/2-1) return false;
            int step = left==length/2 ? -1 : 1;
            Continue(a,edge,step,out int n,out int d);
            return Mathf.Min(a,adjacent[a,edge]) < Mathf.Min(n,adjacent[n,d]);
        }

        // A corner shared by three or four lots has a single paved centre. Each
        // quadrant contributes its own part, preserving per-cell scoring masks.
        bool Junction(int edge)
        {
            int rightEdge = (edge+1)&3;
            int a = adjacent[cell,edge], b = adjacent[cell,rightEdge];
            int c = adjacent[a,(opposite[cell,edge]+3)&3];
            if (types[a]==0 || types[b]==0 || types[c]==0) return false;
            int mask = (1<<type)|(1<<types[a])|(1<<types[b])|(1<<types[c]);
            return mask==14 || (type==types[c] && types[a]==types[b] && type!=types[a]);
        }

        void Corner(int edge)
        {
            if (!Junction(edge)) return;
            space=Space.Edge;
            rotation=edge;
            Box(.468f,.013f,.468f,.064f,.039f,.064f,0xCCAC82);
            Box(.473f,.051f,.473f,.054f,.005f,.054f,0xEFD09C);
        }

        // Endpoints are chosen in each district's own drawing plane. The physical
        // boundary runs in opposite directions for the two incident cells.
        struct Frame
        {
            public Vector3 origin, axisX, axisZ, normal, east, north;
            public Lot lot;
            public bool orchard;

            public Vector2 Plan(int edge, float lateral, float depth)
            {
                Vector3 r = Rotate(new Vector3(lateral,0,depth),edge);
                var p = origin + axisX*r.x + axisZ*r.z;
                float scale = 150 / Vector3.Dot(normal,p);
                return new Vector2(50+scale*Vector3.Dot(p,east),50+scale*Vector3.Dot(p,north));
            }
        }

        Frame Layout(int id)
        {
            Frame f = default;
            f.orchard = LayoutType(id) == 2 && SecondPlan(Style(id));
            int face = (int)Board.FaceOf(id);
            f.origin = PlanetBuildingSurface.CubePoint(face, (Board.ColOf(id) - 1) * 2f / 3, (Board.RowOf(id) - 1) * 2f / 3);
            Vector3 center = PlanetBuildingSurface.CubePoint(face, 0, 0);
            f.axisX = (PlanetBuildingSurface.CubePoint(face, 1, 0) - center) * (2f / 3);
            f.axisZ = (PlanetBuildingSurface.CubePoint(face, 0, 1) - center) * (2f / 3);
            int x = Board.ColOf(id) - 1, z = Board.RowOf(id) - 1;
            f.lot = (Lot)(Mathf.Abs(x) + Mathf.Abs(z));
            // Templates point to the right edge or the (+X,+Z) corner. Rotate
            // the axes, never the asymmetric lot outline, into that orientation.
            int turn = LayoutTurn(id);
            if (f.lot != Lot.Centre)
            {
                Vector3 reference = new Vector3(1, 0, f.lot == Lot.Corner ? 1 : 0);
                turn = 0;
                while (turn < 3 && Rotate(reference, turn) != new Vector3(x, 0, z)) turn++;
            }
            Vector3 Axis(Vector3 v)
            {
                Vector3 r = Rotate(v, turn);
                return f.axisX*r.x + f.axisZ*r.z;
            }
            Vector3 a = Axis(Vector3.right), b = Axis(Vector3.forward);
            f.normal = ((f.origin + (a+b)*.5f).normalized + (f.origin - (a+b)*.5f).normalized +
                      (f.origin + (a-b)*.5f).normalized + (f.origin - (a-b)*.5f).normalized).normalized;
            // The drawing plane uses the projected vertical as its first axis.
            // Reversing the order rotates the footprint on skewed corner lots.
            f.north = Vector3.ProjectOnPlane(b, f.normal).normalized;
            f.east = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(a, f.normal), f.north).normalized;
            if (f.lot == Lot.Edge && (LayoutTurn(id) & 1) != 0) f.north = -f.north;
            return f;
        }

        // The inner anchor is the real mouth of the street between buildings.
        // Solve for its intersection with the projected boundary, not the midpoint.
        struct Entrance
        {
            public Vector2 anchor;
            public bool horizontal;
            public float offset;
            public float width;
        }

        static Entrance Mouth(Frame f, int d, int kind)
        {
            Vector2 mid = f.Plan(d,0,.5f);
            Vector2 outward = (mid-new Vector2(50,50)).normalized;
            bool horizontal = Mathf.Abs(outward.x)>Mathf.Abs(outward.y);
            bool corner = f.lot==Lot.Corner, centre = f.lot==Lot.Centre;
            bool plus = outward.y>0;
            float z = kind==2 ? centre ? 44 : corner ? 63 : 50 :
                      kind==3 ? centre ? 61 : corner ? 52 : 56 :
                      centre ? 65 : corner ? 51 : 46;
            float x = kind==2 ? centre ? (plus ? 51 : 48) : corner ? (plus ? 53 : 45) : (plus ? 50 : 64) :
                      kind==3 ? centre ? (plus ? 65 : 30) : corner ? (plus ? 44 : 41) : (plus ? 46 : 39.5f) :
                      centre ? 46 : corner ? 60 : 49;
            Vector2 anchor = new Vector2(horizontal ? 50 : x,z);
            float Lo(float k)
            {
                var p = f.Plan(d,k,.5f);
                return horizontal ? p.y-z : p.x-x;
            }
            float start=-.32f, end=.32f;
            bool positive = Lo(start)>0;
            for (int i=0;i<10;i++)
            {
                float m=(start+end)*.5f;
                if ((Lo(m)>0)==positive) start=m;
                else end=m;
            }
            return new Entrance
            {
                anchor=anchor, horizontal=horizontal, offset=(start+end)*.5f,
                width=kind==2 ? 2.2f : horizontal ? 4.1f : centre ? 3.6f : plus ? 3 : 2.2f
            };
        }

        static Vector3 V(Vector2 p,float h) => new Vector3(p.x,h,p.y);

        // Adjacent lots use different tangent planes. Project the shared
        // midpoint from cube space too, instead of averaging projected ends.
        void EndStrip(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 mid, int color)
        {
            var start = (a+b)*.5f;
            Quad(a,start,mid,d,color,1,1);
            Quad(start,b,c,mid,color,1,1);
        }

        void Ribbon(Frame f,int d,Entrance lane,float gate,float half,float reach,
                    float height,int color,float inset)
        {
            space=Space.Ground;
            Vector2 left=f.Plan(d,gate-half,reach), rightEnd=f.Plan(d,gate+half,reach);
            Vector2 across=lane.horizontal ? Vector2.up : Vector2.right;
            if (Vector2.Dot(across,rightEnd-left)<0) across = -across;
            Vector2 start=lane.anchor, end=(left+rightEnd)*.5f;
            Vector2 bend=Vector2.Dot(end-start,across)*across;
            Vector2 extent = across*(lane.width+inset);
            Vector2 last=(rightEnd-left)*.5f;
            float previousHeight=height;
            Vector2 previous=start;
            Vector2 prevWidth=extent;
            // Ease lateral displacement so the two halves meet with a common tangent.
            for (int i=1; i<=9; i++)
            {
                float t=i/9f;
                float u=Mathf.SmoothStep(0,1,Mathf.InverseLerp(lane.horizontal ? .37f : .56f,1,t));
                Vector2 p=Vector2.Lerp(start,end,t)+bend*(u-t);
                Vector2 width=Vector2.Lerp(extent,last,u);
                float y=Mathf.Lerp(height, height+(lane.horizontal ? 0 : .19f),u);
                var a=V(previous-prevWidth,previousHeight);
                var b=V(previous+prevWidth,previousHeight);
                if (i==9 && reach==.5f)
                    EndStrip(a,b,V(rightEnd,y),V(left,y),V(f.Plan(d,gate,reach),y),color);
                else Quad(a,b,V(p+width,y),V(p-width,y),color,1,2);
                previousHeight=y;
                previous=p;
                prevWidth=width;
            }
        }

        void Route(Frame f,int d,Entrance lane,float gate,float reach,bool primary)
        {
            bool farm = type==2;
            float size = (farm ? .029f : primary ? .052f : .039f);
            float level = lane.horizontal ? .97f : .78f;
            Ribbon(f,d,lane,gate,size+.009f,reach,level-.31f,farm ? Bank : 0xC2997D,.8f);
            Ribbon(f,d,lane,gate,size,reach,level,farm ? Water : Walk,0);
        }

        void JoinDistrict(Frame frame)
        {
            joinedBeds=0;
            for (int d=0;d<4;d++)
            {
                int n=adjacent[cell,d], other=types[n], reverse=opposite[cell,d];
                bool same=other==type, mixed=other!=0 && !same;
                // RefreshArea evaluates the lower-ID side for mixed frontages.
                bool landmark = proposedCell < 0 ? features[cell,d] :
                    mixed && (cell < n ? Landmark(cell,d) : Landmark(n,reverse));
                var lane=Mouth(frame,d,type);
                float gate=lane.offset;
                Frame neighbour=default;
                Entrance mate=default;
                if (other!=0)
                {
                    neighbour=Layout(n);
                    mate=Mouth(neighbour,reverse,other);
                    if (same || landmark)
                    {
                        float w=frame.lot==Lot.Centre ? 2 : 1;
                        float v=neighbour.lot==Lot.Centre ? 2 : 1;
                        gate=Mathf.Clamp((lane.offset*w-mate.offset*v)/(w+v),-.225f,.225f);
                    }
                }
                rotation=d;
                if (type==3 || type==2)
                {
                    bool primary=lane.horizontal;
                    bool through=same || (mixed && (landmark || type==3));
                    // A secondary canal only branches at a real outlet. The centre
                    // plot also needs its existing feeder between the lower fields.
                    if (type==3 || primary || through || (lot==Lot.Centre && lane.anchor.x==51))
                    {
                        float stop=through ? mixed ? .46f : .5f : primary ? .414f : .31f;
                        Route(frame,d,lane,through ? gate : lane.offset,stop,primary || (same && mate.horizontal));
                    }
                }
                space=Space.Edge;
                if (same)
                {
                    if (type==1) Gallery(frame,gate);
                    if (type==2) MergeBeds(frame,neighbour,d,reverse,gate);
                }
                else if (mixed) Frontage(frame,d,other,gate,landmark);
                else Box(0,.014f,.483f,.95f,.018f,.019f,type==1 ? Steel : type==2 ? Jade : Clay);
                Corner(d);
            }
            if (type==2) GrowRemainingBeds();
        }

        // A row may pass over the lot line only if there is tilled soil on both
        // sides. Sample the same intervals in reverse order on the other lot.
        static readonly Rect[][] Beds =
        {
            new[] {new Rect(5,50,40,19), new Rect(5,73,40,21), new Rect(57,50,38,25), new Rect(57,79,38,15)},
            new[] {new Rect(19,56,29,20), new Rect(52,56,28,21), new Rect(19,79,26,10)},
            new[] {new Rect(48,25,28,13), new Rect(48,41,27,16), new Rect(26,68,23,11)}
        };

        // On an orchard corner the row of fruit trees sits inside the narrow
        // edge. Both neighbours must test the same reduced field for merging.
        static Rect Plot(Lot shape, int index, bool orchard)
        {
            if (shape == Lot.Corner && index == 0 && orchard) return new Rect(48,30,28,9);
            return Beds[(int)shape][index];
        }

        // A bed can extend through one outside boundary. Only matching banks
        // can merge; the irrigation outlet keeps its own clear interval.
        int joinedBeds;

        static int PlantAt(Frame f,int d,float lateral)
        {
            Vector2 p=f.Plan(d,lateral,.37f);
            var delta=f.Plan(d,0,.5f)-new Vector2(50,50);
            bool side=Mathf.Abs(delta.x)>Mathf.Abs(delta.y);
            Rect[] beds=Beds[(int)f.lot];
            for (int i=0;i<beds.Length;i++)
            {
                bool useSide=f.lot==Lot.Centre ? i%2==0 : i!=2;
                if (side==useSide && Plot(f.lot,i,f.orchard).Contains(p)) return i;
            }
            return -1;
        }

        void MergeBeds(Frame f,Frame neighbour,int d,int reverse,float gate)
        {
            int n=adjacent[cell,d], sign=cell<n ? 1 : -1;
            int best=0,first=0,run=0,bed=-1,prev=-1;
            for (int i=0;i<20;i++)
            {
                float x=(i-9.5f)*.04f*sign;
                int a=PlantAt(f,d,x), b=PlantAt(neighbour,reverse,-x);
                if (a<0 || b<0 || Mathf.Abs(x-gate)<.095f) { run=0; continue; }
                int key=a*4+b;
                run=key==prev ? run+1 : 1;
                prev=key;
                if (run>best) { best=run; first=i+1-run; bed=a; }
            }
            if (best<3) return;
            joinedBeds |= 1<<bed;
            Rect r=Plot(lot,bed,secondPlan);
            float mid=(first+best*.5f-10)*.04f*sign, half=best*.02f;
            Vector2 Last(float v) => f.Plan(d,mid+(2*v-1)*half,.5f);
            Vector2 l=Last(0), h=Last(1);
            bool side=Mathf.Abs(h.y-l.y)>Mathf.Abs(h.x-l.x);
            Vector2 outAxis=side ? Vector2.right : Vector2.up;
            if (Vector2.Dot(outAxis,(l+h)*.5f-r.center)<0) outAxis=-outAxis;
            Vector2 diff=(side ? Vector2.up : Vector2.right)*(side ? r.height : r.width)*.5f;
            if (Vector2.Dot(diff,h-l)<0) diff=-diff;
            Vector2 start=r.center-outAxis*(side ? r.width : r.height)*.5f;
            float length=Vector2.Distance(start,(l+h)*.5f);
            int rows=Mathf.Clamp((best+1)/2,2,4);
            int color=(cell+n)%3;
            space=Space.Ground;
            // Taper the entire field into the common opening, with uninterrupted
            // furrows. Do not leave either original rectangle under the splice.
            void Row(float a,float b,float y,int tint)
            {
                Vector2 First(float v) => start+diff*(2*v-1);
                int count=Mathf.Max(3,Mathf.CeilToInt(length/6));
                for (int i=0;i<count;i++)
                {
                    Vector3 Point(float v,int k)
                    {
                        float t=k/(float)count;
                        Vector2 p=Vector2.Lerp(First(v),Last(v),t);
                        return V(p,y);
                    }
                    if (i+1==count)
                        EndStrip(Point(a,i),Point(b,i),V(Last(b),y),V(Last(a),y),V(Last((a+b)*.5f),y),tint);
                    else Quad(Point(a,i),Point(b,i),Point(b,i+1),Point(a,i+1),tint,1,2);
                }
            }
            Row(0,1,1.08f,0x795136);
            for (int j=0;j<rows;j++)
            {
                float v = (j+.5f)/rows;
                BeginRow(start+diff*(2*v-1), Last(v), j, rows, r.center, joined: true);
                Row((j+.075f)/rows,(j+.925f)/rows,1.9f,CropColor(color,false));
                Row((j+.27f)/rows,(j+.73f)/rows,2.24f,CropColor(color,true));
            }
            growingRow = false;
        }

        void GrowRemainingBeds()
        {
            for (int i=0;i<Beds[(int)lot].Length;i++)
            {
                if ((joinedBeds & (1<<i))!=0) continue;
                int crop=lot switch
                {
                    Lot.Centre => i==0 || i==3 ? 0 : alternate ? i : 3-i,
                    Lot.Edge => i==1 ? 0 : (i==0)==alternate ? 1 : 2,
                    _ => i==1 ? 2 : (i==0)==alternate ? 0 : 1
                };
                Grow(i,crop);
            }
        }

        static int CropColor(int crop,bool tip) => crop switch
        {
            0 => tip ? 0xC2DD65 : 0x8DB651,
            1 => tip ? 0xFFE48A : 0xF8C851,
            _ => tip ? 0x97CE62 : 0x418654
        };

        void FeedPipe(Frame f,float x,float depth)
        {
            var start=V(f.Plan(rotation,x,depth),3.05f);
            space=Space.Ground;
            Vector3 port=ports[0];
            foreach (var p in ports)
                if ((start-p).sqrMagnitude < (start-port).sqrMagnitude) port=p;
            if ((start-port).sqrMagnitude>1) Tube(start,port,1.42f,Copper,8);
            space=Space.Edge;
        }

        void Gallery(Frame f,float gate)
        {
            float sign=cell<adjacent[cell,rotation] ? 1 : -1;
            float pipe=gate-sign*.034f, aux=gate+sign*.005f;
            Box(gate+sign*.067f,.014f,.41f,.087f,.018f,.18f,Slate);
            Box(gate+sign*.067f,.032f,.443f,.009f,.003f,.048f,Stone);
            Box(gate,.02f,.426f,.093f,.024f,.029f,Steel);
            Box(gate,.044f,.426f,.104f,.008f,.031f,Ink);
            Tube(new Vector3(pipe,.064f,.367f),new Vector3(pipe,.064f,.5f),.017f,Copper,8);
            Tube(new Vector3(aux,.062f,.367f),new Vector3(aux,.062f,.5f),.01f,0xB3CDD3,8);
            Tube(new Vector3(pipe,.064f,.423f),new Vector3(pipe,.064f,.437f),.021f,0x995033,8);
            Box(gate-sign*.014f,.017f,.365f,.081f,.061f,.035f,0x47576B);
            Box(gate-sign*.014f,.076f,.365f,.085f,.009f,.04f,0xE2AC5F);
            FeedPipe(f,pipe,.365f);
        }

        // The facilities are silhouettes made of a few substantial parts. Leave
        // a clear aperture at the gate rather than putting props in the road.
        void Frontage(Frame frame,int d,int other,float x,bool highlight)
        {
            int pair=type+other;
            int surface=pair==3 ? 0x8B9F9D : pair==4 ? 0x616575 : 0xE4C69F;
            float middle=.5f-HalfStreet/2;
            Box(0,.013f,middle,2*Curb,LaneTop-.013f,HalfStreet,surface);
            for (int sign=-1;sign<=1;sign+=2)
            {
                int next=types[adjacent[cell,(d+sign)&3]];
                if (next!=0 && next!=type && sign<0) continue;
                bool straight=Continue(cell,d,sign,out _,out _);
                Box(middle*sign,.013f,middle,HalfStreet,LaneTop-.013f,HalfStreet,
                    straight ? surface : 0xD7C49E);
                if (straight && pair==5 && type==2)
                {
                    Box(middle*sign,LaneTop,.472f,HalfStreet,.006f,.046f,Bank);
                    Box(middle*sign,.042f,.472f,HalfStreet,.006f,.035f,Water);
                }
            }

            if (pair==5) Quay(x,highlight);
            if (pair==4) FactoryGate(x,highlight);
            if (pair==3) Pump(frame,x,highlight);
        }

        void Quay(float x,bool highlight)
        {
            if (type==2)
            {
                Box(0,LaneTop,.472f,2*Curb,.006f,.046f,Bank);
                Box(0,.042f,.472f,2*Curb,.006f,.035f,Water);
                if (!highlight) return;
                Box(x,.022f,.453f,.118f,.029f,.088f,0x8F592F);
                for (int i=0;i<5;i++) Box(x,.05f,.42f+.016f*i,.12f,.008f,.014f,0xEBB269);
            }
            else
            {
                Box(0,LaneTop,.475f,2*Curb,.005f,.046f,Walk);
                if (!highlight) return;
                float sign=x>0 ? -1 : 1;
                for (int i=0;i<2;i++)
                {
                    float pos=x+sign*(.124f+.097f*i);
                    Box(pos,.035f,.47f,.085f,.028f,.047f,0x965339);
                    Box(pos,.063f,.47f,.09f,.012f,.051f,Stone);
                    for (int j=-2;j<=2;j++)
                        Box(pos+j*.018f,.075f,.471f,.018f,.028f,.057f,
                            j%2!=0 ? 0xFFF1C0 : i==0 ? 0xE84E32 : 0x29988B);
                }
            }
        }

        void FactoryGate(float x,bool highlight)
        {
            if (type==3) Box(0,LaneTop,.46f,2*Curb,.006f,.024f,Stone);
            if (!highlight) return;
            for (int i=-2;i<=2;i++)
                Box(x+i*.026f,LaneTop,.481f,.013f,.006f,.038f,0xFFEDC0);
            if (type==3) return;
            Box(x,.015f,.40f,.113f,.017f,.10f,Slate);
            for (int s=-1;s<=1;s+=2)
            {
                float p=x+s*.078f;
                Box(p,.018f,.447f,.032f,.07f,.04f,Ink);
                Box(p,.088f,.447f,.036f,.013f,.044f,0xFFC052);
                Box(p+s*.075f,.027f,.45f,.12f,.024f,.014f,Steel);
            }
        }

        void Pump(Frame frame,float x,bool highlight)
        {
            if (type==2)
            {
                Box(0,LaneTop,.457f,2*Curb,.006f,.03f,0x567D49);
                if (!highlight) return;
                Box(x,.024f,.467f,.066f,.025f,.062f,Water);
                float s=x>0 ? -1 : 1;
                for (int i=1;i<=3;i++)
                    Post(x+s*(.036f+.077f*i),.038f,.46f,.034f,i==2 ? .053f : .04f,
                        i==2 ? Leaf : 0x468749,7);
            }
            else
            {
                Box(0,LaneTop,.46f,2*Curb,.005f,.017f,Steel);
                if (!highlight) return;
                FeedPipe(frame,x,.388f);
                Tube(new Vector3(x,.06f,.385f),new Vector3(x,.06f,.459f),.016f,Copper,8);
                Post(x,.018f,.388f,.02f,.057f,Copper,8);
                Box(x,.023f,.454f,.112f,.055f,.088f,Ink);
                Box(x,.078f,.454f,.099f,.012f,.079f,0xA7CDD0);
                Post(x,.09f,.454f,.035f,.013f,Jade,10);
                Post(x,.103f,.454f,.022f,.006f,0x5DDCD2,10);
            }
        }
    }
}
