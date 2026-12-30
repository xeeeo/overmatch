# Run outside the exported project with --script. Exercise the actual menu signals.
extends SceneTree

func _initialize():
    call_deferred("verify")

func has_text(app, expected):
    for label in app.find_children("*","Label",true,false):
        if label.text == expected:
            return true
    return false

func verify():
    var app = load("res://scenes/main.tscn").instantiate()
    root.add_child(app)
    var factions = ["COALITION", "DIRECTORATE"]
    for i in range(2):
        await process_frame
        for label in app.find_children("*","Label",true,false):
            if label.text.contains("01    SKIRMISH"):
                label.get_parent().pressed.emit()
                break
        await process_frame
        var maps = app.find_children("*","OptionButton",true,false)
        if maps.is_empty():
            quit(1)
            return
        var picker = maps[0]
        for index in range(picker.item_count):
            if picker.get_item_text(index).contains("Broken Crossing"):
                picker.item_selected.emit(index)
                break
        await process_frame
        var choices = app.find_children("*","OptionButton",true,false)
        if choices.size()<7 or choices[2].selected!=0 or choices[5].selected!=1:
            quit(2)
            return
        choices[2].item_selected.emit(i)
        choices[5].item_selected.emit(1-i)
        for b in app.find_children("*","Button",true,false):
            if b.text.begins_with("DEPLOY"):
                b.pressed.emit()
                break
        for frame in range(40):
            await process_frame
        if not has_text(app,"BROKEN CROSSING (2)") or not has_text(app,factions[i]+" COMMAND"):
            quit(3)
            return
        print("DEPLOY passed for ",factions[i])
        app.ShowMenu()
        await process_frame
    # Allow the mixer to retire the last match's welcome and ambient streams.
    app.queue_free()
    await process_frame
    await create_timer(0.18).timeout
    quit(0)
