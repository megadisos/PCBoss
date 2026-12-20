package co.pcboss.control;
import android.app.*;
import android.content.*;
import android.graphics.Color;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Bundle;
import android.speech.RecognizerIntent;
import android.view.*;
import android.webkit.*;
import android.widget.*;
import java.io.*;
import java.util.*;
import org.json.JSONObject;

public class Main extends Activity
{
    WebView web;
    SharedPreferences prefs;
    boolean full;
    static final int BG = 0xff081323, SKY = 0xff68eaff;
    @Override public void onCreate(Bundle bundle)
    {
        super.onCreate(bundle);
        prefs = getSharedPreferences("control", MODE_PRIVATE);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        getWindow().setStatusBarColor(BG);
        getWindow().setNavigationBarColor(BG);
        start(getIntent());
    }
    @Override protected void onNewIntent(Intent i)
    {
        super.onNewIntent(i);
        start(i);
    }
    void start(Intent intent)
    {
        Uri uri = intent.getData();
        if (uri != null && "pcboss".equals(uri.getScheme()) && "link".equals(uri.getHost()) &&
            uri.getPathSegments().size() == 2)
        {
            form(uri.getPathSegments().get(0), uri.getPathSegments().get(1));
            return;
        }
        String ip = prefs.getString("ip", ""), key = prefs.getString("key", "");
        if (valid(ip, key))
            connect(ip, key);
        else
            form(ip, "");
    }
    boolean valid(String ip, String key)
    {
        if (!ip.matches("\\d{1,3}(\\.\\d{1,3}){3}") || !key.matches("[a-f0-9]{32}"))
            return false;
        String[] parts = ip.split("\\.");
        for (String p : parts)
            if (Integer.parseInt(p) > 255 || !Integer.toString(Integer.parseInt(p)).equals(p))
                return false;
        int a = Integer.parseInt(parts[0]), b = Integer.parseInt(parts[1]);
        return a == 10 || (a == 192 && b == 168) || (a == 172 && b >= 16 && b <= 31) ||
            (a == 100 && b >= 64 && b <= 127);
    }
    TextView label(String text, int sp, int color)
    {
        TextView v = new TextView(this);
        v.setText(text);
        v.setTextColor(color);
        v.setTextSize(sp);
        v.setPadding(0, 24, 0, 24);
        return v;
    }
    void form(String ip, String token)
    {
        immersive(false);
        ScrollView sc = new ScrollView(this);
        sc.setBackgroundColor(BG);
        LinearLayout l = new LinearLayout(this);
        l.setOrientation(LinearLayout.VERTICAL);
        int p = (int)(getResources().getDisplayMetrics().density * 24);
        l.setPadding(p, p * 2, p, p);
        sc.addView(l);
        l.addView(label("PC BOSS   /   VOZ", 16, SKY));
        l.addView(label("Conectar al PC", 30, Color.WHITE));
        l.addView(label("En el PC abre Control móvil y genera el QR. Escanéalo con la cámara del celular y toca " +
                        "Abrir PCBoss Voz, o escribe los datos aquí.",
                        16, 0xffb8ccde));
        EditText address = new EditText(this), key = new EditText(this);
        address.setHint("IP del PC");
        address.setSingleLine(true);
        address.setText(ip);
        key.setHint("Clave de sesión");
        key.setSingleLine(true);
        key.setInputType(0x81);
        key.setText(token);
        l.addView(address);
        l.addView(key);
        l.addView(label("Confirma que la IP coincide con la de tu PC. Para conectarte fuera de casa, usa " +
                        "Tailscale en ambos dispositivos.",
                        14, 0xffb8ccde));
        Button b = new Button(this);
        b.setText("Conectar");
        b.setTextColor(BG);
        GradientDrawable bg = new GradientDrawable();
        bg.setCornerRadius(28);
        bg.setColor(SKY);
        b.setBackground(bg);
        l.addView(b);
        b.setOnClickListener(v -> {
            String host = address.getText().toString().trim().replaceFirst(":18765$", "");
            String secret = key.getText().toString().trim().toLowerCase(Locale.US);
            if (valid(host, secret))
                connect(host, secret);
            else
                toast("Verifica la IP privada y la clave de 32 caracteres.");
        });
        setContentView(sc);
        if (web != null)
        {
            web.destroy();
            web = null;
        }
    }
    void toast(String s)
    {
        Toast.makeText(this, s, Toast.LENGTH_LONG).show();
    }
    void connect(String ip, String key)
    {
        prefs.edit().putString("ip", ip).putString("key", key).apply();
        String base = "http://" + ip + ":18765/";
        try (InputStream in = getAssets().open("remote.html");
             ByteArrayOutputStream out = new ByteArrayOutputStream())
        {
            byte[] buf = new byte[8192];
            int n;
            while ((n = in.read(buf)) > 0)
                out.write(buf, 0, n);
            String html = out.toString("UTF-8")
                              .replace("/*NATIVE*/false", "true")
                              .replace("/*KEY*/location.hash.slice(1)", JSONObject.quote(key));
            web = new WebView(this);
            web.setBackgroundColor(BG);
            WebSettings settings = web.getSettings();
            settings.setJavaScriptEnabled(true);
            settings.setAllowFileAccess(false);
            settings.setAllowContentAccess(false);
            settings.setCacheMode(WebSettings.LOAD_NO_CACHE);
            web.setWebViewClient(new WebViewClient() {
                @Override public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest r)
                {
                    if (!r.isForMainFrame())
                        return true;
                    switch (r.getUrl().toString())
                    {
                    case "pcboss:voice":
                        speak();
                        break;
                    case "pcboss:reset":
                        prefs.edit().clear().apply();
                        view.post(() -> form("", ""));
                        break;
                    case "pcboss:full":
                        immersive(true);
                        break;
                    case "pcboss:normal":
                        immersive(false);
                        break;
                    }
                    return true;
                }
                @Override public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest req)
                {
                    String u = req.getUrl().toString();
                    if (u.startsWith("blob:") || u.equals(base + "view") || u.equals(base + "state") ||
                        u.equals(base + "command"))
                        return null;
                    return new WebResourceResponse("text/plain", "UTF-8", new ByteArrayInputStream(new byte[0]));
                }
            });
            setContentView(web);
            web.loadDataWithBaseURL(base, html, "text/html", "UTF-8", null);
        }
        catch (Exception ex)
        {
            toast("No se pudo preparar el control.");
            form(ip, key);
        }
    }
    void immersive(boolean value)
    {
        full = value;
        getWindow().getDecorView().setSystemUiVisibility(value ? View.SYSTEM_UI_FLAG_FULLSCREEN |
                                                                     View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY |
                                                                     View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
                                                               : 0);
        if (value)
            getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        else
            getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
    }
    void speak()
    {
        Intent i = new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
        i.putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM);
        i.putExtra(RecognizerIntent.EXTRA_LANGUAGE, "es-CO");
        i.putExtra(RecognizerIntent.EXTRA_PROMPT, "Abre ventana cámaras · Vuelve a mosaico");
        try
        {
            startActivityForResult(i, 7);
        }
        catch (ActivityNotFoundException e)
        {
            toast("Activa el reconocimiento de voz de Android o dicta con tu teclado.");
        }
    }
    @Override protected void onActivityResult(int req, int result, Intent data)
    {
        super.onActivityResult(req, result, data);
        immersive(full);
        if (req == 7 && result == RESULT_OK && data != null && web != null)
        {
            ArrayList<String> list = data.getStringArrayListExtra(RecognizerIntent.EXTRA_RESULTS);
            if (list != null && !list.isEmpty())
                web.evaluateJavascript("heard(" + JSONObject.quote(list.get(0)) + ")", null);
        }
    }
    @Override public void onBackPressed()
    {
        if (full && web != null)
            web.evaluateJavascript("leave()", null);
        else
            super.onBackPressed();
    }
    @Override protected void onPause()
    {
        super.onPause();
        if (web != null)
            web.onPause();
    }
    @Override protected void onResume()
    {
        super.onResume();
        if (web != null)
            web.onResume();
    }
    @Override protected void onDestroy()
    {
        if (web != null)
            web.destroy();
        super.onDestroy();
    }
}
