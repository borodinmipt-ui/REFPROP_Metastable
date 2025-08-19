using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using MCS; // from IRefProp32.cs

enum MetaPhase { None = 0, Liquid = 1, Vapor = 2 }

class Program
{
    // Adjust to your REFPROP 32-bit install path
    static readonly string RefpropRoot = @"C:\Program Files (x86)\Refprop";

    [DllImport("kernel32", CharSet = CharSet.Unicode)]
    static extern bool SetDllDirectory(string lpPathName);

    static string Pad(string s, int n) => (s ?? "").PadRight(n);
    static double ParseD(string s) =>
        double.Parse((s ?? "0").Trim().Replace(',', '.'),
            NumberStyles.Float, CultureInfo.InvariantCulture);

    // String buffer lengths for REFPROP legacy API
    const int LF = 10000, LH = 600, LR = 3, LE = 10000;

    static void Main(string[] args)
    {
        try
        {
            MetaPhase meta = ParseMeta(args); // --meta=liq|vap
            Console.WriteLine($"Start. meta={meta}");

            // 1) Load REFPROP.dll
            if (Directory.Exists(RefpropRoot)) SetDllDirectory(RefpropRoot);

            string fluids = Path.Combine(RefpropRoot, "fluids");
            string hmx = Path.Combine(fluids, "HMX.BNC");
            string r134a = Path.Combine(fluids, "R134A.FLD");

            if (!File.Exists(Path.Combine(RefpropRoot, "REFPROP.dll")))
            { Console.WriteLine("Не найден REFPROP.dll"); return; }
            if (!File.Exists(hmx) || !File.Exists(r134a))
            { Console.WriteLine("Не найдены HMX.BNC или R134A.FLD в " + fluids); return; }

            // 2) Setup REFPROP for pure R134a
            int lf = LF, lh = LH, lr = LR, le = LE;
            string hfld = Pad(r134a + "|", lf);
            string hrf = Pad("DEF", lr);
            string herr = new string(' ', le);
            string hmxn = Pad(hmx, lh);

            int nc = -1, ierr = 0;
            IRefProp32.SETUPdll(ref nc, ref hfld, ref hmxn, ref hrf, ref ierr, ref herr, ref lf, ref lh, ref lr, ref le);
            nc = 1; herr = new string(' ', le);
            IRefProp32.SETUPdll(ref nc, ref hfld, ref hmxn, ref hrf, ref ierr, ref herr, ref lf, ref lh, ref lr, ref le);
            if (ierr != 0) { Console.WriteLine("SETUP: " + herr.Trim()); return; }

            // Composition: pure R134a
            double[] x = new double[20]; x[0] = 1.0;

            // molar mass (g/mol)
            double wm = 0; IRefProp32.WMOLdll(x, ref wm);

            // Critical point
            double Tc = 0, Pc = 0, Dc = 0; int ierrc = 0; string herrc = new string(' ', le); int lec = le;
            IRefProp32.CRITPdll(x, ref Tc, ref Pc, ref Dc, ref ierrc, ref herrc, ref lec);
            Console.WriteLine($"Critical: Tc={Tc:G6} K, Pc={Pc:G6} kPa");

            // 3) Inputs/outputs
            string baseDir = AppContext.BaseDirectory;
            string gasIn = args.Length >= 1 && !args[0].StartsWith("--", StringComparison.OrdinalIgnoreCase)
                ? args[0] : Path.Combine(baseDir, "TrueData_Gas.txt");
            string gasOut = args.Length >= 2 && !args[1].StartsWith("--", StringComparison.OrdinalIgnoreCase)
                ? args[1] : Path.Combine(baseDir, "calc_vs_ref_gas.txt");
            string liquidIn = Path.Combine(baseDir, "TrueData_Liquid.txt");
            string liquidOut = Path.Combine(baseDir, "calc_vs_ref_liquid.txt");
            string metaOnlyOut = Path.Combine(baseDir, "calc_vs_ref_meta_only.txt");

            using var metaW = new StreamWriter(metaOnlyOut, false, new UTF8Encoding(false));
            metaW.WriteLine($"REFPROP metastable-only report — R134a (wm={wm:n3} g/mol)  meta={meta}");
            metaW.WriteLine($"Columns: T[K]  P[Pa]  v_ref[m^3/kg]  v_calc[m^3/kg]  rel.err[%]  phase  note");
            metaW.WriteLine(new string('-', 120));

            // 4) Process available files
            if (File.Exists(gasIn))
            {
                ProcessFile("gas", gasIn, gasOut, x, wm, meta, Tc, metaW);
                Console.WriteLine("Готово (газ): " + Path.GetFullPath(gasOut));
            }
            else
            {
                Console.WriteLine("Файл не найден (газ): " + gasIn);
            }

            if (File.Exists(liquidIn))
            {
                ProcessFile("liquid", liquidIn, liquidOut, x, wm, meta, Tc, metaW);
                Console.WriteLine("Готово (жидкость): " + Path.GetFullPath(liquidOut));
            }
            else
            {
                Console.WriteLine("Файл не найден (жидкость): " + liquidIn);
            }

            Console.WriteLine("Готово (метастабильные только): " + Path.GetFullPath(metaOnlyOut));
        }
        catch (Exception ex)
        {
            Console.WriteLine("Fatal: " + ex);
        }
    }

    static MetaPhase ParseMeta(string[] args)
    {
        foreach (var a in args)
        {
            if (a.StartsWith("--meta=", StringComparison.OrdinalIgnoreCase))
            {
                var v = a.Substring(7).Trim().ToLowerInvariant();
                if (v == "liq" || v == "liquid") return MetaPhase.Liquid;
                if (v == "vap" || v == "vapor" || v == "gas") return MetaPhase.Vapor;
            }
        }
        return MetaPhase.None;
    }

    static void ProcessFile(string tag, string inPath, string outPath, double[] x, double wm, MetaPhase meta, double Tc, StreamWriter metaOnly)
    {
        using var r = new StreamReader(inPath);
        using var w = new StreamWriter(outPath, false, new UTF8Encoding(false));

        w.WriteLine($"REFPROP TXT report — R134a  [{tag}]  meta={meta}");
        w.WriteLine($"Source: {Path.GetFullPath(inPath)}");
        w.WriteLine(new string('-', 140));
        w.WriteLine(FormatRow("T[K]", "P[Pa]", "v_ref [m^3/kg]", "v_calc [m^3/kg]", "rel.err [%]", "phase", "ierr", "herr"));
        w.WriteLine(new string('-', 140));

        string? line; int lineNo = 0, ok = 0, bad = 0, metaCount = 0;

        while ((line = r.ReadLine()) != null)
        {
            lineNo++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (lineNo == 1 && line.Trim().StartsWith("T", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.TrimStart().StartsWith("#")) continue;

            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) { bad++; continue; }

            double T = ParseD(parts[0]);        // K
            double vRef = ParseD(parts[1]);     // m^3/kg
            double PPa = ParseD(parts[2]);      // Pa
            double PkPa = PPa / 1000.0;         // REFPROP expects kPa

            // Base flash: T,P
            double d = 0, Dl = 0, Dv = 0, q = 0, e = 0, h = 0, s = 0, cv = 0, cp = 0, wv = 0;
            var xL = new double[20]; var xV = new double[20];
            int ierr = 0; string herr = new string(' ', LE); int le = LE;

            double Tfor = T; // TPFLSH modifies inputs
            double Pfor = PkPa;

            IRefProp32.TPFLSHdll(ref Tfor, ref Pfor, x, ref d, ref Dl, ref Dv, xL, xV,
                                 ref q, ref e, ref h, ref s, ref cv, ref cp, ref wv,
                                 ref ierr, ref herr, ref le);

            bool twoPhase = (ierr == 0 && q > 0.0 && q < 1.0 && Dl > 0 && Dv > 0);

            double vCalc; string phase; bool wroteMeta = false;

            if (meta != MetaPhase.None && T < Tc - 1e-8)
            {
                // Evaluate both Psat(T) and Tsat(P) (best-effort)
                double PsatT = double.NaN, TsatP = double.NaN;
                try
                {
                    // Psat(T)
                    double Ts = T; double Ps = 0, DlS = 0, DvS = 0;
                    int kphS = 1, ierrS = 0; string herrS = new string(' ', LE); int leS = LE;
                    var xliq = new double[20]; var xvap = new double[20];
                    IRefProp32.SATTdll(ref Ts, x, ref kphS, ref Ps, ref DlS, ref DvS, xliq, xvap, ref ierrS, ref herrS, ref leS);
                    if (ierrS == 0) PsatT = Ps;
                }
                catch { /* ignore */ }
                try
                {
                    // Tsat(P)
                    double PforSat = PkPa; double Ts2 = 0, Dl2 = 0, Dv2 = 0;
                    int kphP = 1, ierrP = 0; string herrP = new string(' ', LE); int leP = LE;
                    var xliq2 = new double[20]; var xvap2 = new double[20];
                    IRefProp32.SATPdll(ref PforSat, x, ref kphP, ref Ts2, ref Dl2, ref Dv2, xliq2, xvap2, ref ierrP, ref herrP, ref leP);
                    if (ierrP == 0) TsatP = Ts2;
                }
                catch { /* ignore */ }

                bool attempt = twoPhase;
                if (!double.IsNaN(PsatT))
                {
                    if (meta == MetaPhase.Liquid && PkPa <= PsatT) attempt = true;     // on vapor side of Psat
                    if (meta == MetaPhase.Vapor && PkPa >= PsatT) attempt = true;     // on liquid side of Psat
                }
                if (!double.IsNaN(TsatP))
                {
                    if (meta == MetaPhase.Liquid && T >= TsatP) attempt = true;        // superheated liquid
                    if (meta == MetaPhase.Vapor && T <= TsatP) attempt = true;        // subcooled vapor
                }

                if (attempt)
                {
                    int kph = (meta == MetaPhase.Liquid) ? 1 : 2;
                    double dMeta = 0;
                    int ierr2 = 0; string herr2 = new string(' ', LE); int le2 = LE;
                    double Tcopy = T, Pcopy = PkPa;

                    IRefProp32.TPRHOdll(ref Tcopy, ref Pcopy, x, ref kph, ref dMeta, ref ierr2, ref herr2, ref le2);

                    if (ierr2 == 0 && dMeta > 0)
                    {
                        // Homogeneous phase at found density = metastable branch
                        double pOut = 0, uOut = 0, hOut = 0, sOut = 0, cvOut = 0, cpOut = 0, wOut = 0, hjt = 0;
                        IRefProp32.THERMdll(ref Tcopy, ref dMeta, x, ref pOut, ref uOut, ref hOut, ref sOut, ref cvOut, ref cpOut, ref wOut, ref hjt);

                        double rho = dMeta * wm; // kg/m3
                        vCalc = 1.0 / rho;
                        phase = (meta == MetaPhase.Liquid) ? "meta-liquid" : "meta-vapor";

                        // write into meta-only file
                        double relErrMeta = (vCalc - vRef) / vRef * 100.0;
                        metaOnly.WriteLine(FormatMetaRow(T, PPa, vRef, vCalc, relErrMeta, phase,
                            twoPhase ? "from-2phase" : "off-saturation"));
                        wroteMeta = true;
                        metaCount++;

                        // Normal per-file output row (meta result)
                        double relErr = relErrMeta;
                        w.WriteLine(FormatRow(
                            T.ToString("G9", CultureInfo.InvariantCulture),
                            PPa.ToString("G12", CultureInfo.InvariantCulture),
                            vRef.ToString("G10", CultureInfo.InvariantCulture),
                            vCalc.ToString("G10", CultureInfo.InvariantCulture),
                            relErr.ToString("G8", CultureInfo.InvariantCulture),
                            phase, ierr2.ToString(), herr2.Trim()
                        ));
                        ok++;
                        continue; // go next line
                    }
                    else
                    {
                        // could not compute meta; fall back below
                        ierr = ierr2; herr = herr2;
                    }
                }
            }

            // Fallback: previous behavior (single-phase or two-phase mix)
            (vCalc, phase) = FinishAsBefore(twoPhase, d, Dl, Dv, wm, q);
            double relErrBase = (vCalc - vRef) / vRef * 100.0;

            w.WriteLine(FormatRow(
                T.ToString("G9", CultureInfo.InvariantCulture),
                PPa.ToString("G12", CultureInfo.InvariantCulture),
                vRef.ToString("G10", CultureInfo.InvariantCulture),
                vCalc.ToString("G10", CultureInfo.InvariantCulture),
                relErrBase.ToString("G8", CultureInfo.InvariantCulture),
                phase, ierr.ToString(), herr.Trim()
            ));
            ok++;

            if (lineNo % 500 == 0) Console.WriteLine($"[{tag}] processed {lineNo} rows, meta={metaCount}");
        }

        w.WriteLine(new string('-', 140));
        w.WriteLine($"Rows OK: {ok}, skipped: {bad}");
        Console.WriteLine($"[{tag}] done. Rows={ok}, skipped={bad}, metaRows={metaCount}");
    }

    static (double vCalc, string phase) FinishAsBefore(bool twoPhase, double d, double Dl, double Dv, double wm, double q)
    {
        if (twoPhase && Dl > 0 && Dv > 0 && q >= 0 && q <= 1)
        {
            // mixture rule by mass fraction (your previous logic)
            double rho_l = Dl * wm; // kg/m3
            double rho_v = Dv * wm; // kg/m3
            if (rho_l > 0 && rho_v > 0)
            {
                double vCalcMix = q / rho_v + (1.0 - q) / rho_l;
                return (vCalcMix, "two-phase-mix");
            }
        }
        if (d <= 0) return (double.NaN, "n/a");
        double rho = d * wm; // kg/m3
        double vCalc = 1.0 / rho;
        return (vCalc, "single");
    }

    static string FormatRow(string T, string P, string vref, string vcalc, string err, string phase, string ierr, string herr)
    {
        return string.Format(CultureInfo.InvariantCulture,
            "{0,10}  {1,12}  {2,14}  {3,14}  {4,10}  {5,15}  {6,4}  {7}",
            T, P, vref, vcalc, err, phase, ierr, herr);
    }

    static string FormatMetaRow(double T, double PPa, double vref, double vcalc, double relErr, string phase, string note)
    {
        return string.Format(CultureInfo.InvariantCulture,
            "{0,10:G9}  {1,12:G12}  {2,14:G10}  {3,14:G10}  {4,10:G8}  {5,15}  {6}",
            T, PPa, vref, vcalc, relErr, phase, note);
    }
}
