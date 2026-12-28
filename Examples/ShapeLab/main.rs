fn cycle() {
    set_value("model", (value("model") + 1) % 3);
}

fn erase() {
    clear("chart");
    set_text("status", "Click the canvas to draw");
}

fn draw() {
    clear("chart");
    for (i, height) in [80, 124, 104, 148].iter().copied().enumerate() {
        let x = 30 + i as i32 * 66;
        rect("chart", x, 198 - height, 38, height, 0x345fe0);
        ellipse("chart", x + 12, 174 - height, 14, 14, 0x139672);
        draw_text("chart", x + 6, 206, &format!("Q{}", i + 1), 0x263857);
    }
    line("chart", 16, 198, 290, 198, 0x263857);
    set_text("status", "Quarterly totals");
}
