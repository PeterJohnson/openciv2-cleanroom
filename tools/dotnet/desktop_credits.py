"""Inspect local About from the live Civilopedia menu using physical input."""


def check_credits(driver, window, wait, capture, *, installed):
    before = wait(lambda s: (s.get("play") or {}).get("CanAct"))
    path = "single-player.menu/classic.PEDIA/9f0"
    if installed:
        driver.play_command(window, wait, path)
    else:
        driver.chord("Alt_L", "p")
        wait(lambda s: s["menu"][path][0]["open"])
        driver.key("b")

    def visible(s):
        page = s.get("creditPage") or {}
        return page.get("viewport", 0) > 0 and page["extent"] > 0

    pages = {}
    for edition in ("base", "multiplayer", "fantastic-worlds", "scenarios"):
        state = wait(visible)
        if edition == "base":
            assert state["creditPage"]["selection"] == edition
        else:
            driver.click(window, state["creditPage"]["editions"][edition])
        state = wait(lambda s: visible(s) and s["creditPage"]["selection"] == edition and s["creditPage"]["offset"] == 0)
        page = state["creditPage"]
        assert not page["error"] and page["blocks"] > 0 and page["openingText"], page
        pages[edition] = page
        capture("credits-" + edition)
        if installed and edition == "base":
            driver.key("Next")
            wait(lambda s: s["creditPage"]["offset"] > 0)
            driver.key("End")
            wait(lambda s: s["creditPage"]["offset"] >= page["extent"] - page["viewport"] - 1)
            capture("credits-end")
            driver.key("Prior")
            wait(lambda s: s["creditPage"]["offset"] < page["extent"] - page["viewport"] - 1)
            driver.key("Home")
            wait(lambda s: s["creditPage"]["offset"] == 0)
    if installed:
        driver.key("Escape")
    else:
        driver.click(window, page["close"])
    after = wait(lambda s: not s.get("creditsOpen") and (s.get("play") or {}).get("CanAct"))
    assert not after.get("creditPage") and before["play"]["Observation"] == after["play"]["Observation"]
    assert before.get("command") == after.get("command")
    return pages
