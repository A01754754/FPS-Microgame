using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.FPS.UI;

// Pinta todo el HUD de azul/cian estilo Halo.
// Ponlo en el objeto GameHUD (o en HUD). También pinta los elementos que aparecen
// después (al cambiar de arma, notificaciones, objetivos...).
public class HaloHudColors : MonoBehaviour
{
    [Tooltip("Color principal del HUD")]
    public Color MainColor = new Color(0.30f, 0.80f, 1.00f, 1f);

    [Tooltip("Color de los fondos de las barras (más oscuro)")]
    public Color BackgroundColor = new Color(0.05f, 0.20f, 0.35f, 1f);

    [Tooltip("Objetos que NO se pintan (por ejemplo, la mira o un ícono que quieras dejar igual)")]
    public List<GameObject> Ignore = new List<GameObject>();

    readonly HashSet<Object> m_Done = new HashSet<Object>();
    float m_NextScan;

    void Start()
    {
        Recolor();
    }

    void Update()
    {
        // Revisa cada medio segundo si apareció algo nuevo en el HUD
        if (Time.unscaledTime >= m_NextScan)
        {
            m_NextScan = Time.unscaledTime + 0.5f;
            Recolor();
        }
    }

    void Recolor()
    {
        // Barras que cambian de color solas (jetpack, carga del arma...)
        foreach (var bar in GetComponentsInChildren<FillBarColorChange>(true))
        {
            if (!m_Done.Add(bar) || IsIgnored(bar.transform)) continue;
            bar.DefaultForegroundColor = WithAlpha(MainColor, bar.DefaultForegroundColor.a);
            bar.FlashForegroundColorFull = Color.white;
            bar.DefaultBackgroundColor = WithAlpha(BackgroundColor, bar.DefaultBackgroundColor.a);
        }

        // La mira la maneja su propio script; no la tocamos
        var crosshair = FindAnyObjectByType<CrosshairManager>();
        Image crosshairImage = crosshair ? crosshair.CrosshairImage : null;

        foreach (var image in GetComponentsInChildren<Image>(true))
        {
            if (image == crosshairImage || !m_Done.Add(image) || IsIgnored(image.transform)) continue;
            image.color = PickColor(image.color);
        }

        foreach (var text in GetComponentsInChildren<TMP_Text>(true))
        {
            if (!m_Done.Add(text) || IsIgnored(text.transform)) continue;
            text.color = WithAlpha(MainColor, text.color.a);
        }

        foreach (var text in GetComponentsInChildren<Text>(true))
        {
            if (!m_Done.Add(text) || IsIgnored(text.transform)) continue;
            text.color = WithAlpha(MainColor, text.color.a);
        }
    }

    // Colores oscuros pasan a ser fondo azul oscuro; los claros/vivos pasan a cian
    Color PickColor(Color original)
    {
        float brightness = original.maxColorComponent;
        Color target = brightness < 0.35f ? BackgroundColor : MainColor;
        return WithAlpha(target, original.a);
    }

    bool IsIgnored(Transform t)
    {
        foreach (var go in Ignore)
            if (go && t.IsChildOf(go.transform)) return true;
        return false;
    }

    static Color WithAlpha(Color c, float a)
    {
        c.a = a;
        return c;
    }
}
