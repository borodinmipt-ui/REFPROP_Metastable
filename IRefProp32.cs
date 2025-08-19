//
// IRefProp32 — P/Invoke for 32-bit REFPROP.dll (StdCall).
// Build the project as x86; path to DLL is set via SetDllDirectory in Program.cs
//
using System.Runtime.InteropServices;

namespace MCS
{
    public static class IRefProp32
    {
        private const string Dll = "REFPROP.dll";

        // ==== BASE / COMPONENTS ====
        // Note: this SETUPdll signature (legacy) has NO "z" array.
        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void SETUPdll(
            ref int nc,
            [MarshalAs(UnmanagedType.VBByRefStr)] ref string hfld,
            [MarshalAs(UnmanagedType.VBByRefStr)] ref string hhmx,
            [MarshalAs(UnmanagedType.VBByRefStr)] ref string href,
            ref int ierr,
            [MarshalAs(UnmanagedType.VBByRefStr)] ref string herr,
            ref int lf, ref int lh, ref int lr, ref int le);

        // ==== FLASH / SATURATION / PROPERTIES ====
        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void TPFLSHdll(
            ref double t, ref double p, double[] z,
            ref double d, ref double dl, ref double dv, double[] x, double[] y,
            ref double q, ref double u, ref double h, ref double s, ref double cv, ref double cp, ref double w,
            ref int ierr, [MarshalAs(UnmanagedType.VBByRefStr)] ref string herr, ref int lerr);

        // Solve T–P–rho with phase flag: kph = 1(liq), 2(vap), 0(auto equilibrium)
        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void TPRHOdll(
            ref double t, ref double p, double[] x,
            ref int kph, ref double d,
            ref int ierr, [MarshalAs(UnmanagedType.VBByRefStr)] ref string herr, ref int lerr);

        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void SATPdll(
            ref double p, double[] x, ref int kph, ref double t, ref double Dl, ref double Dv,
            double[] xliq, double[] xvap, ref int ierr, [MarshalAs(UnmanagedType.VBByRefStr)] ref string herr, ref int lerr);

        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void SATTdll(
            ref double t, double[] x, ref int kph, ref double p, ref double Dl, ref double Dv,
            double[] xliq, double[] xvap, ref int ierr, [MarshalAs(UnmanagedType.VBByRefStr)] ref string herr, ref int lerr);

        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void SATSPLNdll(
            double[] x, ref int ierr, [MarshalAs(UnmanagedType.VBByRefStr)] ref string herr, ref int lerr);

        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void CRITPdll(
            double[] x, ref double tc, ref double pc, ref double Dc, ref int ierr, [MarshalAs(UnmanagedType.VBByRefStr)] ref string herr, ref int lerr);

        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void WMOLdll(double[] x, ref double wm);

        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void THERMdll(
            ref double t, ref double d, double[] x,
            ref double p, ref double u, ref double h, ref double s, ref double cv, ref double cp, ref double w, ref double hjt);

        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void TRNPRPdll(
            ref double t, ref double d, double[] x,
            ref double eta, ref double tcx, ref int ierr, [MarshalAs(UnmanagedType.VBByRefStr)] ref string herr, ref int lerr);

        // ==== MIX (Fortran) ====
        [DllImport(Dll, CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        public static extern void SETMIXdll(
            [MarshalAs(UnmanagedType.VBByRefStr)] ref string hmxnme,
            [MarshalAs(UnmanagedType.VBByRefStr)] ref string hfmix,
            [MarshalAs(UnmanagedType.VBByRefStr)] ref string hrf,
            ref int nccp,
            [MarshalAs(UnmanagedType.VBByRefStr)] ref string hfiles,
            double[] x,
            ref int ierr,
            [MarshalAs(UnmanagedType.VBByRefStr)] ref string herr,
            ref int hmxnmeLen, ref int hfmixLen, ref int hrfLen, ref int hfilesLen, ref int herrLen);
    }
}
