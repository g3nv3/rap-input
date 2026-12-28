// TinyASR 39021c5372df3d311c9968583c60331e03ab097b
// https://github.com/dkaraush/tinyasr (GPL-3.0)
async function createSession({wasm, model, vad, lang}) {
  const unzip = async bytes => new Uint8Array(await new Response(
    new Blob([bytes]).stream().pipeThrough(new DecompressionStream("gzip"))
  ).arrayBuffer());
  const x = (await WebAssembly.instantiate(wasm, {env:{now:()=>performance.now()/1000}})).instance.exports;
  function put(bytes) {
    const p=x.tinyasr_alloc(bytes.length);
    new Uint8Array(x.memory.buffer,p,bytes.length).set(bytes);
    return p;
  }
  function read(p) {
    const buf=new Uint8Array(x.memory.buffer);
    return new TextDecoder().decode(buf.subarray(p,buf.indexOf(0,p)));
  }
  const weights=await unzip(model), detector=await unzip(vad);
  const a=put(weights), b=put(detector), err=put(new Uint8Array(512));
  const m=x.tinyasr_load(a,weights.length,b,detector.length,err,512);
  if(!m) throw Error(read(err));
  x.tinyasr_dealloc(a,weights.length);
  x.tinyasr_dealloc(b,detector.length);
  const session=x.tinyasr_session_new(m,put(new TextEncoder().encode(lang+"\0")),x.tinyasr_clock(),4,0,err,512);
  if(!session) throw Error(read(err));
  const pcm=x.tinyasr_alloc(4096);
  let fixed=[], draft=[], last="";
  return chunk=>{
    if(chunk){
      if(chunk.length>1024) throw Error("Oversized audio block");
      new Float32Array(x.memory.buffer,pcm,chunk.length).set(chunk);
    }
    const result=chunk?x.tinyasr_session_push(session,pcm,chunk.length):x.tinyasr_session_finish(session);
    const events=JSON.parse(read(result));
    if(chunk&&!events.length)return;
    for(const ev of events){
      if(ev.type==="partial")draft=ev.open.concat(ev.tail);
      if(ev.type==="commit"){fixed.push(...ev.words);draft=[];}
      if(ev.type==="replace"){fixed=ev.words;draft=[];}
    }
    const text=fixed.concat(draft).map((w,i)=>(i&&!w.join?" ":"")+w.text).join("").trim();
    if(!chunk)x.tinyasr_session_free(session);
    if(!chunk||text!==last)self.postMessage({type:chunk?"preview":"final",text});
    last=text;
  };
}
let consume;
self.onmessage=async({data})=>{
  try{
    if(data.type==="init"){
      consume=await createSession(data);
      self.postMessage({type:"ready"});
    }else if(data.type==="audio")consume(data.chunk);
    else if(data.type==="finish")consume(null);
  }catch(err){self.postMessage({error:String(err)});}
};


