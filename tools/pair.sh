#!/bin/sh
ffmpeg -loglevel error -y -i public/demo.mp4 -i public/control.mp4 -filter_complex "[0:v]crop=480:720:240:0[a];[1:v]crop=480:720:240:0[b];[a][b]hstack=inputs=2,drawbox=x=0:y=0:w=480:h=720:color=0xced4d7:t=fill:enable='between(t,3,4.5)'[v]" -map "[v]" -c:v libx264 -preset veryfast -crf 16 public/pair.mp4
