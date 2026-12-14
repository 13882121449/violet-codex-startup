// 通过二进制管道直接送入编码器，避免生成几百张临时帧。
const path = require('path');
const {spawn} = require('child_process');
process.chdir(path.join(__dirname,'..'));
const frames = spawn(path.resolve('验证/校片_v3.exe'),['--movie'],{windowsHide:true,stdio:['ignore','pipe','inherit']});
const movie = spawn('ffmpeg',['-v','error','-n','-f','rawvideo','-pix_fmt','bgra','-s','1600x900','-framerate','60','-i','pipe:0','-i','assets/1214_暮港原声_v1.wav','-vf','scale=in_range=full:out_range=tv:out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-c:v','libx264','-crf','15','-preset','fast','-threads','5','-g','120','-c:a','aac','-b:a','224k','-movflags','+faststart',process.argv[2] || 'assets/1214_暮港来信_60帧_v3.mp4'],{windowsHide:true,stdio:['pipe','inherit','inherit']});
frames.stdout.pipe(movie.stdin);
movie.stdin.on('error',()=>{frames.stdout.destroy();process.exitCode=1;});
frames.on('close',code=>{ if(code) process.exitCode=1; });
movie.on('close',code=>{ if(code) process.exitCode=1; });
