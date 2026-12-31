set pagination off
set breakpoint pending on
set debuginfod enabled off
break STEPControl_Reader::ReadFile
commands
silent
printf "OCC reader hit\n"
bt 3
continue
end
break STEPControl_Writer::Transfer
commands
silent
printf "OCC transfer hit\n"
bt 3
continue
end
break STEPControl_Writer::Write
commands
silent
printf "OCC writer hit\n"
bt 3
continue
end
run
