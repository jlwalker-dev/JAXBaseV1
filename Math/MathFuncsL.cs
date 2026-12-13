using JAXBase.Core;
using JAXBase.Utilities;
using System.Text.RegularExpressions;

namespace JAXBase.Math
{
    public class MathFuncsL
    {
        public static JAXObjects.Token L(AppClass App, string _rpn, List<string> pop)
        {
            bool done;
            JAXObjects.Token tAnswer = new();

            // token types (_ is var, N=Numeric, C=character, etc)
            string stype1 = (pop.Count > 0 ? pop[0][..1] : string.Empty);
            string stype2 = (pop.Count > 1 ? pop[1][..1] : string.Empty);
            string stype3 = (pop.Count > 2 ? pop[2][..1] : string.Empty);

            // get the variable names or values
            string string1 = (pop.Count > 0 ? pop[0][1..] : string.Empty);
            string string2 = (pop.Count > 1 ? pop[1][1..] : string.Empty);
            string string3 = (pop.Count > 2 ? pop[2][1..] : string.Empty);

            // translate into numbers for certain commands
            if (double.TryParse(string1.Trim(), out double val1) == false) val1 = 0D;
            if (double.TryParse(string2.Trim(), out double val2) == false) val2 = 0D;
            if (double.TryParse(string2.Trim(), out double val3) == false) val3 = 0D;

            int intval1 = (int)val1;
            int intval2 = (int)val2;
            int intval3 = (int)val3;

            switch (_rpn)
            {
                case "`JSONTOCURSOR":
                    if (stype1.Equals("C"))
                    {
                        // Does the file exist?
                        string path = AppHelper.FindPathForFile(string1);
                        string fName = JAXLib.JustFName(string1);

                        // If there's a path, the file was found
                        if (string.IsNullOrEmpty(path) == false)
                        {
                            if (string.IsNullOrEmpty(stype2))
                            {
                                // empty string so give it a alias name
                                string2 = "X" + Program.CurrentApp.SystemCounter();
                            }
                            else if (stype2.Equals("C") == false)
                                throw new Exception($"11||JSONToCursor");
                            else
                            {
                                string2 = string2.Trim();

                                // Is it a legal name?
                                if (AppHelper.IsLegalObjectName(string2))
                                {
                                    if (Program.CurrentApp.CurrentDS.IsWorkArea(string2))
                                        throw new Exception($"24|{string2}|JSONToCursor");
                                }
                                else
                                    throw new Exception($"|{string2}|JSONToCursor");
                            }

                            intval3 = 0;
                            if (string.IsNullOrEmpty(stype3) == false)
                            {
                                if (stype3.Equals("L"))
                                    intval3 = string3.Contains('T', StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                                else
                                    throw new Exception("11||JSONToCursor");
                            }

                            VFPUtilities.JSONToCursor(path + fName, string2, intval3 > 0);
                        }
                        else
                            throw new Exception($"1|{string1}|JSONToCursor");
                    }
                    else
                        throw new Exception($"1|{string1}|JSONToCursor");

                    break;

                case "`JSONTOOBJ":          // TODO
                    // --------------------------------------------------------------------------------- TODO
                    break;

                case "`JUSTDRIVE":          // TODO 
                    // --------------------------------------------------------------------------------- TODO
                    break;

                case "`JUSTEXT":
                    tAnswer._avalue[0].Value = JAXLib.JustExt(string1);
                    break;

                case "`JUSTFNAME":
                    tAnswer._avalue[0].Value = JAXLib.JustFName(string1);
                    break;

                case "`JUSTPATH":
                    tAnswer._avalue[0].Value = JAXLib.JustPath(string1);
                    break;

                case "`JUSTSTEM":
                    tAnswer._avalue[0].Value = JAXLib.JustStem(string1);
                    break;

                case "`KBBUFFER":
                    // --------------------------------------------------------------------------------- TODO
                    break;

                case "`KEY":
                    // --------------------------------------------------------------------------------- TODO
                    AppErrorHandling.SetError(1999, _rpn[..1], System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LASTKEY":
                    // --------------------------------------------------------------------------------- TODO
                    AppErrorHandling.SetError(1999, _rpn[..1], System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LEFT":   // Return the left part of a string
                    if (stype1.Equals("C") && stype2.Equals("N"))
                    {
                        if (val2 == 0)
                            tAnswer._avalue[0].Value = string.Empty;
                        else if (val2 > string1.Length)
                            tAnswer._avalue[0].Value = string1;
                        else
                            tAnswer._avalue[0].Value = string1[..intval2];
                    }
                    else
                        AppErrorHandling.SetError(11, string.Empty, System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LEFTC":
                    // ---------------------------------------------------------------------------------
                    break;

                case "`LEN":  // Return the length of a string
                    if (stype1.Equals("C"))
                    {
                        intval1 = string1.Length;
                        tAnswer._avalue[0].Value = intval1;
                    }
                    else
                        AppErrorHandling.SetError(11, string.Empty, System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LENC":
                    // ---------------------------------------------------------------------------------
                    AppErrorHandling.SetError(1999, _rpn[..1], System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LIKE": // TODO NOW
                    // --------------------------------------------------------------------------------- TODO
                    AppErrorHandling.SetError(1999, _rpn[..1], System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LIKEC":
                    // ---------------------------------------------------------------------------------
                    AppErrorHandling.SetError(1999, _rpn[..1], System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LOADPICTURE": // TODO NOW
                    // --------------------------------------------------------------------------------- TODO
                    AppErrorHandling.SetError(1999, _rpn[..1], System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LOCK8":
                    // --------------------------------------------------------------------------------- TODO
                    AppErrorHandling.SetError(1999, _rpn[..1], System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LOG":
                    if (stype1.Equals("N"))
                        tAnswer.Element.Value = System.Math.Log(val1);
                    else
                        AppErrorHandling.SetError(11, _rpn[..1], System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LOG10":
                    if (stype1.Equals("N"))
                        tAnswer.Element.Value = System.Math.Log10(val1);
                    else
                        AppErrorHandling.SetError(11, _rpn[..1], System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LOWER":  // Convert a string to lower case
                    if (stype1.Equals("C"))
                        tAnswer._avalue[0].Value = string1.ToLower();
                    else
                        AppErrorHandling.SetError(11, string.Empty, System.Reflection.MethodBase.GetCurrentMethod()!.Name);
                    break;

                case "`LTRIM":
                    done = false;
                    pop[0] = pop.Count > 1 ? "" : "C ";
                    bool caseSensitive = false;
                    if (pop.Count > 1 && pop[1][0] == 'N')
                    {
                        caseSensitive = pop[1][1..].Equals("1");
                        pop[1] = "";
                    }

                    while (!done && string1.Length > 0)
                    {
                        string2 = string1;
                        for (int i = 0; i < pop.Count; i++)
                        {
                            if (pop[i].Length > 1)
                            {
                                // Found a trim character, remove it from the end of the string if it exists
                                // while being repective of case sensitivity requests
                                string look4 = (caseSensitive ? @"^(?i)[" : @"^(") + pop[i][1..] + (caseSensitive ? "]" : ")") + @"+";
                                string1 = Regex.Replace(string1, look4, "");
                            }
                        }

                        done = string2.Equals(string1);
                    }

                    tAnswer.Element.Value = string1;
                    break;

                default:
                    throw new Exception("1999|" + _rpn);
            }

            return tAnswer;
        }
    }
}
