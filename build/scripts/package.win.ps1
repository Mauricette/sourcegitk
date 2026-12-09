Remove-Item -Path build\SourceGitK\*.pdb -Force
Compress-Archive -Path build\SourceGitK -DestinationPath "build\sourcegitk_${env:VERSION}.${env:RUNTIME}.zip" -Force
