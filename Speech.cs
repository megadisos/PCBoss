using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using NAudio.Wave;
sealed class Speech : IDisposable
{
    [DllImport("libvosk")]
    static extern IntPtr vosk_model_new(string path);
    [DllImport("libvosk")]
    static extern void vosk_model_free(IntPtr m);
    [DllImport("libvosk")]
    static extern IntPtr vosk_recognizer_new_grm(IntPtr m, float rate, byte[] json);
    [DllImport("libvosk")]
    static extern int vosk_recognizer_accept_waveform(IntPtr r, byte[] data, int count);
    [DllImport("libvosk")]
    static extern IntPtr vosk_recognizer_result(IntPtr r);
    [DllImport("libvosk")]
    static extern void vosk_recognizer_free(IntPtr r);
    [DllImport("libvosk")]
    static extern void vosk_set_log_level(int value);
    IntPtr model, recognizer;
    WaveInEvent mic;
    readonly object gate = new object();
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    public void Start(string words, Action<string> result, Action failed)
    {
        if (WaveIn.DeviceCount < 1)
            throw new Exception("No hay micrófono de PC. Usa el control Android.");
        if (!Directory.Exists("voz"))
            throw new Exception("Extrae primero todo el ZIP de PCBoss.");
        vosk_set_log_level(-1);
        model = vosk_model_new("voz");
        if (model == IntPtr.Zero)
            throw new Exception("Modelo de voz no disponible.");
        var grammar = new List<string> { "[unk]",
                                         "vuelve a mosaico",
                                         "volver al mosaico",
                                         "volver a mosaico",
                                         "vuelve al mosaico",
                                         "regresa al mosaico",
                                         "mosaico",
                                         "cambio pantalla",
                                         "cambio de pantalla",
                                         "cambia pantalla",
                                         "cambia de pantalla",
                                         "cambiar pantalla",
                                         "cambiar de pantalla",
                                         "siguiente pantalla",
                                         "cambiar de monitor",
                                         "actualiza el mosaico",
                                         "página siguiente",
                                         "página anterior",
                                         "abre ventana cámaras",
                                         "abre la ventana de cámaras",
                                         "abre cámaras",
                                         "abre el asistente",
                                         "abre la ventana",
                                         "abre el",
                                         "abre la",
                                         "abrir",
                                         "muestra",
                                         "ventana número",
                                         "abre ventana",
                                         "estado del pc",
                                         "explorador de archivos",
                                         "consola de google",
                                         "dónde jugar",
                                         "abre tienda",
                                         "chat ge pe te" };
        grammar.AddRange(Regex
                             .Matches(("uno dos tres cuatro cinco seis siete ocho nueve diez once doce trece " +
                                       "catorce quince dieciséis diecisiete dieciocho diecinueve veinte tienda " +
                                       words)
                                          .ToLowerInvariant(),
                                      @"[a-zñáéíóúü]+")
                             .Cast<Match>()
                             .Select(x => x.Value)
                             .Distinct()
                             .Take(400)
                             .Select(w => "abre ventana " + w));
        recognizer = vosk_recognizer_new_grm(model, 16000, Encoding.UTF8.GetBytes(json.Serialize(grammar) + "\0"));
        if (recognizer == IntPtr.Zero)
            throw new Exception("No se pudo cargar el vocabulario.");
        mic = new WaveInEvent { WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 100 };
        mic.RecordingStopped += (s, e) =>
        {
            if (e.Exception != null)
                failed();
        };
        mic.DataAvailable += (s, e) =>
        {
            lock (gate)
            {
                if (recognizer == IntPtr.Zero ||
                    vosk_recognizer_accept_waveform(recognizer, e.Buffer, e.BytesRecorded) != 1)
                    return;
                var p = vosk_recognizer_result(recognizer);
                int i = 0;
                while (Marshal.ReadByte(p, i) != 0)
                    i++;
                var a = new byte[i];
                Marshal.Copy(p, a, 0, i);
                string text =
                    json.Deserialize<Dictionary<string, string>>(Encoding.UTF8.GetString(a)) ["text"].Trim();
                if (text.Length > 0 && !text.Contains("[unk]"))
                    result(text);
            }
        };
        mic.StartRecording();
    }
    public void Dispose()
    {
        if (mic != null)
        {
            try
            {
                mic.StopRecording();
                mic.Dispose();
            }
            catch
            {
            }
            mic = null;
        }
        lock (gate)
        {
            if (recognizer != IntPtr.Zero)
                vosk_recognizer_free(recognizer);
            if (model != IntPtr.Zero)
                vosk_model_free(model);
            recognizer = model = IntPtr.Zero;
        }
    }
}
