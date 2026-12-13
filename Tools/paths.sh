# Where the editor and Blender live, for every shell in Tools (sourced, not run): this machine's or the colleague's install.
# A path of your own: UNITY=… or BLENDER=… in the environment.
U7C="/c/Program Files/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"; U7D="/d/Apps/Unity/Hub/Editor/7000.0.0a22/Editor/Unity.exe"
UNITY="${UNITY:-$([ -e "$U7C" ] && echo "$U7C" || echo "$U7D")}"
B5D="/d/Apps/Steam/steamapps/common/Blender/blender.exe"; B5C="/c/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe"
BLENDER="${BLENDER:-$([ -e "$B5D" ] && echo "$B5D" || echo "$B5C")}"
