extends SceneTree

# Get attribution and licence texts from the same engine that performs the export.
func _init():
    var out = FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
    if not out:
        quit(1)
        return
    out.store_line(Engine.get_license_text())
    for component in Engine.get_copyright_info():
        out.store_line("\n" + component.name)
        for part in component.parts:
            out.store_line("Licence: " + part.license)
            for holder in part.copyright:
                out.store_line(holder)
    var texts = Engine.get_license_info()
    for key in texts:
        out.store_line("\n" + key + "\n" + texts[key])
    out.close()
    quit()
