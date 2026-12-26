fn on_input() {
    let s = text("input").replace("\r\n", "\n").replace('\r', "\n");
    let count = s.chars().count();
    let visible = s.chars().filter(|c| !c.is_whitespace()).count();
    let lines = if s.is_empty() { 0 } else { 1 + s.matches('\n').count() };
    set_text("stats", &format!(
        "字符 {count}    非空白 {visible}    行 {lines}    UTF-8  {} B", s.len()
    ));
}

fn on_clear() {
    set_text("input", "");
    on_input();
    focus("input");
}
