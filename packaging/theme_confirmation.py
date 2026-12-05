def update_confirmation(script):
    """Check the rendered layer that owns the selected skin's artwork."""
    previous = (
        "return [...document.querySelectorAll('.main-surface,[data-app-shell-main-surface=default]')]"
        ".some(e => e.clientWidth > 250 && e.clientHeight > 200 && (skin === 'native' || "
        "(skin === 'daisy' && portrait.parentElement === e) || "
        "artUrls.some(url=>getComputedStyle(e).backgroundImage.includes(url))));"
    )
    if script.count(previous) != 1:
        raise ValueError("Expected one cafe background check in the original settings script")
    return script.replace(previous, """return [...document.querySelectorAll(surfaceSelector)].some(surface => {
      if (surface.clientWidth <= 250 || surface.clientHeight <= 200) return false;
      if (skin === 'native') return true;
      if (skin === 'daisy') return portrait.parentElement === surface;
      const artwork = getComputedStyle(surface, '::before').backgroundImage;
      return artUrls.some(url => artwork.includes(url));
    });""")
