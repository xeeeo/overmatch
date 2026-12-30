# Drive only initial host setup. All map, faction, readiness and match controls stay live.
extends SceneTree

func _initialize():
    call_deferred("host")

func host():
    var args = OS.get_cmdline_user_args()
    if args.size() != 2:
        quit(1)
        return
    var app = load("res://scenes/main.tscn").instantiate()
    root.add_child(app)
    await process_frame
    app.find_child("LanSkirmish", true, false).pressed.emit()
    await process_frame
    var choice = app.find_child("Interface", true, false)
    for i in range(choice.item_count):
        if choice.get_item_text(i).get_slice(" ", 0) == args[0]:
            choice.select(i)
            app.find_child("Create", true, false).pressed.emit()
            var deadline = Time.get_ticks_msec() + 15000
            while Time.get_ticks_msec() < deadline:
                await process_frame
                var field = app.find_child("HostInvite", true, false)
                if field and field.text.begins_with(args[0] + ":"):
                    var f = FileAccess.open(args[1] + ".part", FileAccess.WRITE)
                    if f:
                        f.store_string(field.text)
                        f.close()
                        if DirAccess.rename_absolute(args[1] + ".part", args[1]) == OK:
                            print("[LAN] Mac ready for guest")
                            return
                    break
            break
    push_error("Could not host on the selected adapter.")
    quit(1)
