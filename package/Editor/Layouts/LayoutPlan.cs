using System;
using System.Collections.Generic;

namespace RaptorMcp
{
    internal static partial class Bridge
    {
        // Explicit integer mixing keeps the sequence independent of Unity's global
        // random state and of differences between System.Random implementations.
        struct LayoutSequence
        {
            uint state;
            internal LayoutSequence(int seed) { state=unchecked((uint)seed); }
            internal int Pick(int count)
            {
                unchecked
                {
                    uint n=state+=0x9e3779b9u;
                    n=(n^(n>>16))*0x7feb352du;
                    n=(n^(n>>15))*0x846ca68bu;
                    return (int)((n^(n>>16))%(uint)count);
                }
            }
        }

        static int[][] PlanCells(int seed,int rooms,string style)
        {
            if(rooms<2 || rooms>20)throw new ArgumentException("Choose 2..20 rooms.");
            if(style!="compact" && style!="branching" && style!="linear")
                throw new ArgumentException("Use compact, branching or linear.");
            var rng=new LayoutSequence(seed);
            int[] dx={0,1,0,-1}, dz={1,0,-1,0};
            var cells=new int[rooms][];
            cells[0]=new[]{0,0};
            if(style=="linear")
            {
                int direction=rng.Pick(4);
                for(int i=1;i<rooms;i++)cells[i]=new[]{i*dx[direction],i*dz[direction]};
                return cells;
            }

            var occupied=new HashSet<(int,int)>{(0,0)};
            int Neighbors(int x,int z)
            {
                int count=0;
                for(int k=0;k<4;k++)
                    if(occupied.Contains((x+dx[k],z+dz[k])))count++;
                return count;
            }

            // Only grow from an existing cell. This also guarantees that each
            // prefix of the returned list forms a connected layout.
            for(int i=1;i<rooms;i++)
            {
                var candidates=new List<int[]>();
                var seen=new HashSet<(int,int)>();
                int best=int.MinValue;
                for(int j=0;j<i;j++)
                {
                    int px=cells[j][0],pz=cells[j][1];
                    for(int k=0;k<4;k++)
                    {
                        int x=px+dx[k],z=pz+dz[k];
                        if(occupied.Contains((x,z)) || !seen.Add((x,z)))continue;
                        // Compact layouts fill nearby gaps. Branching layouts
                        // favor forks off corridors, with occasional cross-links.
                        int n=Neighbors(x,z);
                        int score=style=="compact" ? 4*n-x*x-z*z :
                            rng.Pick(12)+ (Neighbors(px,pz)==2?5:0) - 6*(n-1);
                        if(score>best){best=score;candidates.Clear();}
                        if(score==best)candidates.Add(new[]{x,z});
                    }
                }
                cells[i]=candidates[rng.Pick(candidates.Count)];
                occupied.Add((cells[i][0],cells[i][1]));
            }
            return cells;
        }

        static int[][] PlanLinks(int[][] cells,int seed,int loops)
        {
            if(loops<0)throw new ArgumentException("Loops must be nonnegative.");
            var rng=new LayoutSequence(seed^0x5b139df3);
            var links=new List<int[]>();
            var spare=new List<int[]>();
            // One edge to an earlier neighbor per room gives an acyclic tree.
            // Leftover neighboring pairs are the only possible extra loops.
            for(int i=1;i<cells.Length;i++)
            {
                var earlier=new List<int[]>();
                for(int j=0;j<i;j++)
                    if(Math.Abs(cells[i][0]-cells[j][0])+Math.Abs(cells[i][1]-cells[j][1])==1)
                        earlier.Add(new[]{j,i});
                if(earlier.Count==0)throw new ArgumentException("Expected connected growth order.");
                int choice=rng.Pick(earlier.Count);
                links.Add(earlier[choice]);
                earlier.RemoveAt(choice);
                spare.AddRange(earlier);
            }
            for(int i=0;i<loops && spare.Count>0;i++)
            {
                int index=rng.Pick(spare.Count);
                links.Add(spare[index]);
                spare.RemoveAt(index);
            }
            return links.ToArray();
        }
    }
}
