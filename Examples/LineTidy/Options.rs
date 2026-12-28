struct CleanOptions {
    trim: bool,
    skip_blank: bool,
    unique: bool,
    sort_lines: bool,
}

fn options() -> CleanOptions {
    CleanOptions {
        trim: value("trim") != 0,
        skip_blank: value("skipBlank") != 0,
        unique: value("unique") != 0,
        sort_lines: value("sortLines") != 0,
    }
}

fn on_defaults() {
    set_value("trim", 1);
    set_value("skipBlank", 1);
    set_value("unique", 1);
    set_value("sortLines", 0);
    on_clean();
}
