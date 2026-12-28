"use strict";
const fs=require("node:fs");
const path=require("node:path");
const load=name=>fs.readFileSync(path.join(__dirname,name));
global.self={postMessage({type,text,error}){
  if(error)throw new Error(error);
  if(type!=="ready")process.stdout.write((type==="final"?"F":"P")+Buffer.from(text).toString("base64")+"\n");
}};
require("./stream.js");
async function run(){
  await self.onmessage({data:{type:"init",wasm:load("tinyasr-relaxed.wasm"),model:load("en-ru-uk.tzf.gz"),vad:load("silero_vad.onnx.gz"),lang:"ru"}});
  let pending=Buffer.alloc(0);
  const a=new Float32Array(1024);
  async function send(bytes){
    for(let i=0;i<bytes.length/2;i++)a[i]=bytes.readInt16LE(2*i)/32768;
    await self.onmessage({data:{type:"audio",chunk:a.subarray(0,bytes.length/2)}});
  }
  for await(const buf of process.stdin){
    const data=Buffer.concat([pending,buf]);
    let i=0;
    for(;i+2048<=data.length;i+=2048)await send(data.subarray(i,i+2048));
    pending=data.subarray(i);
  }
  if(pending.length)await send(pending);
  await self.onmessage({data:{type:"finish"}});
}
run().catch(()=>{process.stdout.write("E\n");process.exitCode=1;});
