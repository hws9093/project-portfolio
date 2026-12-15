type Member={id:string;km?:number};
/** Horizontal distance is never displaced to resolve a crowd; only the row changes. */
export function crewTrackLayout(members:readonly Member[],width:number){
 const size=64,padding=14,pitch=78,gap=4;
 const trackWidth=Number.isFinite(width)?Math.max(size+padding*2,width):size+padding*2;
 const clean=members.map(m=>({id:m.id,km:Number.isFinite(m.km)?Math.max(0,m.km??0):0}));
 const axisKm=Math.max(5,Math.ceil(Math.max(0,...clean.map(m=>m.km))/5)*5);
 const travel=trackWidth-size-padding*2,ends:number[]=[],positions=new Map<string,{x:number;y:number;row:number}>();
 for(const m of [...clean].sort((a,b)=>a.km-b.km||a.id.localeCompare(b.id))){
  const x=padding+travel*m.km/axisKm;
  // Reuse the first non-overlapping row. Never change x to resolve a collision.
  let row=ends.findIndex(end=>end+gap<=x);
  if(row<0)row=ends.length;
  ends[row]=x+size;positions.set(m.id,{x,y:100+row*pitch,row});
 }
 const rows=Math.max(3,ends.length);
 return {size,padding,pitch,axisKm,travel,width:trackWidth,rows,height:296+(rows-3)*pitch,items:clean.map(m=>({...m,...positions.get(m.id)!}))};
}
