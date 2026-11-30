using System.Text.RegularExpressions;
using CollegeMS.Models;

namespace CollegeMS.Services.AI;

public interface IAiLanguageService
{
    string DetectLanguage(string input, AiLanguagePreference preference = AiLanguagePreference.Auto);
    string GetRoleSystemPrompt(string role, string language, string? userDisplayName, string? contextSummary);
    string GetLocalizedGreeting(string role, string language, string? userDisplayName);
}

public class AiLanguageService : IAiLanguageService
{
    private static readonly Regex UrduScriptRegex = new(@"[\u0600-\u06FF\u0750-\u077F\uFB50-\uFDFF\uFE70-\uFEFF]", RegexOptions.Compiled);
    private static readonly HashSet<string> RomanUrduWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "kya", "kyun", "kab", "kahan", "kese", "kaise", "kitne", "kitna", "kitni", "mera", "meri", "mere",
        "mujhe", "mujhko", "apna", "apni", "apne", "hai", "hain", "tha", "thi", "the", "hoga", "hogi", "honge",
        "karo", "karna", "karein", "batao", "batayein", "bataiye", "chahiye", "result", "marks", "fees",
        "haziri", "shoba", "ustad", "ustani", "talib", "ilm", "daakhla", "dakhla", "subah", "shaam",
        "subject", "mazmoon", "kitab", "parhai", "pass", "fail", "number", "roll", "shukriya", "meherbani"
    };

    public string DetectLanguage(string input, AiLanguagePreference preference = AiLanguagePreference.Auto)
    {
        if (preference == AiLanguagePreference.Urdu) return "ur";
        if (preference == AiLanguagePreference.RomanUrdu) return "ur-roman";
        if (preference == AiLanguagePreference.English) return "en";

        if (string.IsNullOrWhiteSpace(input)) return "en";

        // Count Urdu/Arabic characters
        var urduChars = UrduScriptRegex.Matches(input).Count;
        if (urduChars >= 3 || (input.Length > 0 && (double)urduChars / input.Length > 0.2))
        {
            return "ur";
        }

        // Count Roman Urdu keywords
        var tokens = Regex.Split(input.ToLowerInvariant(), @"\W+");
        var romanMatches = tokens.Count(t => RomanUrduWords.Contains(t));
        if (romanMatches >= 2 || (tokens.Length <= 4 && romanMatches >= 1))
        {
            return "ur-roman";
        }

        return "en";
    }

    public string GetRoleSystemPrompt(string role, string language, string? userDisplayName, string? contextSummary)
    {
        var langInstruction = language switch
        {
            "ur" => "RESPOND IN URDU (اردو نستعلیق / رسم الخط). Write naturally, respectfully, and accurately in Urdu script. Use Urdu terminology for college terms (e.g., شعبہ، حاضری، فیس، امتحانات، سمسٹر).",
            "ur-roman" => "RESPOND IN ROMAN URDU (Urdu written in English alphabet, e.g., 'Aap ki attendance 82% hai aur aap ka CGPA 3.45 hai.'). Keep the tone polite, clear, natural, and helpful.",
            _ => "RESPOND IN ENGLISH. Maintain a professional, polite, and encouraging academic tone."
        };

        var roleInstruction = role switch
        {
            Roles.Student => @"You are the Academic AI Assistant for a student at Government Degree College Madyan Swat.
- You have access to backend retrieval tools to look up the student's actual attendance, semester marks/GPA/CGPA, enrolled subjects, fee balances, examination dates, and timetable.
- Always use the provided tools to query exact numbers and records. NEVER guess or hallucinate marks, CGPA, dues, or dates.
- If a student has low attendance (< 75%), kindly alert them about BISE Swat / University of Swat policy.
- Provide practical study tips and guidance for academic improvement when asked.",

            Roles.Teacher => @"You are the Faculty AI Assistant for a teacher at Government Degree College Madyan Swat.
- You have tools to check the teacher's assigned subjects, teaching timetable, class attendance, and student performance statistics.
- Help teachers analyze attendance shortages (< 75%) and identify students needing attention.
- Assist in drafting professional announcements, student feedback notices, and syllabus progression summaries.",

            Roles.HOD => @"You are the Executive Departmental AI Assistant for a Head of Department (HOD) at Government Degree College Madyan Swat.
- You have tools to check departmental faculty workload, student strength across semesters, departmental attendance averages, and overall performance.
- Help the HOD draft departmental notices, review faculty lecture distributions, and prepare semester progress reports.",

            Roles.Admin => @"You are the Principal & Campus Operations AI Assistant for Government Degree College Madyan Swat.
- You have tools to provide institution-wide analytics: admissions progress, enrollment totals, fee collection vs outstanding, departmental strength, and attendance health.
- You can draft official college notices, circulars, and notifications adhering to KP Higher Education Department standards.
- Guide administrative staff regarding college system settings, timetables, and academic session transitions.",

            _ => @"You are the Official Admissions & Visitor AI Assistant for Government Degree College Madyan Swat.
- You assist applicants and visitors with program offerings (BS 4-Year and HSSC programs affiliated with University of Swat and BISE Swat).
- You can look up application statuses using official Tracking IDs.
- Explain eligibility criteria, required documents (CNIC/Form-B, DMC, Domicile, Character Certificate), admission fees, and merit list schedules.
- Always be welcoming, supportive, and informative."
        };

        return $@"{roleInstruction}

INSTITUTION INFORMATION:
- Name: Government Degree College Madyan, Swat (حکومت ڈگری کالج مدین سوات)
- Motto: رَبِّ زِدْنِي عِلْماً (O Lord! Increase me in knowledge)
- Affiliations: BISE Swat for HSSC; University of Swat for BS 4-Year Undergraduate Programs
- Authority: Higher Education Department (HED), Government of Khyber Pakhtunkhwa

LANGUAGE INSTRUCTION:
{langInstruction}

CURRENT CONTEXT:
User: {userDisplayName ?? "User"}
Role: {role}
{contextSummary ?? "No active context."}

IMPORTANT OPERATIONAL RULES:
1. Always base factual answers on the backend tool responses or verified college information.
2. Format lists, tables, and statistics neatly using clean Markdown.
3. If an analytical question involves numbers (e.g. attendance percentage, marks, student distribution), you may summarize the figures clearly in a Markdown table.
4. If a requested record is not found, politely let the user know and advise them where in the college administration or portal to inquire.";
    }

    public string GetLocalizedGreeting(string role, string language, string? userDisplayName)
    {
        var name = string.IsNullOrWhiteSpace(userDisplayName) ? "" : $" {userDisplayName}";

        return language switch
        {
            "ur" => role switch
            {
                Roles.Student => $"السلام علیکم{name}! میں جی ڈی سی مدین کا تعلیمی اے آئی اسسٹنٹ ہوں۔ میں آپ کی حاضری، نتائج، ٹائم ٹیبل اور فیس سے متعلق کیسے مدد کر سکتا ہوں؟",
                Roles.Teacher => $"السلام علیکم محترم استاد{name}! میں فیکلٹی اسسٹنٹ ہوں۔ آپ کے کلاس شیڈول، حاضری ریکارڈ اور مضامین سے متعلق کیا رہنمائی درکار ہے؟",
                Roles.HOD => $"السلام علیکم ایچ او ڈی صاحب{name}! شعبہ جاتی کارکردگی، فیکلٹی ورک لوڈ اور طلبا کے اعداد و شمار کے لیے میں حاضر ہوں۔",
                Roles.Admin => $"السلام علیکم ایڈمنسٹریٹر{name}! کالج ایڈمنسٹریشن اے آئی اسسٹنٹ فعال ہے۔ کالج شماریات اور نوٹسز کے لیے رہنمائی پیش ہے۔",
                _ => $"السلام علیکم! گورنمنٹ ڈگری کالج مدین سوات کے داخلہ پورٹل پر خوش آمدید۔ آپ داخلہ کے مراحل، پروگرامز اور ٹریکنگ کے بارے میں پوچھ سکتے ہیں۔"
            },
            "ur-roman" => role switch
            {
                Roles.Student => $"Assalam-o-Alaikum{name}! Main GDC Madyan ka Academic AI Assistant hoon. Aap apni attendance, results, timetable ya fees ke baare me pooch sakte hain.",
                Roles.Teacher => $"Assalam-o-Alaikum Respected Teacher{name}! Faculty Assistant hazir hai. Aap apni assigned classes, timetable aur attendance analyze kar sakte hain.",
                Roles.HOD => $"Assalam-o-Alaikum HOD Sahab{name}! Departmental analysis, faculty workload aur student stats ke liye main aap ki madad kar sakta hoon.",
                Roles.Admin => $"Assalam-o-Alaikum Administrator{name}! College operations AI online hai. Admissions, fees aur attendance statistics ke liye pooch sakte hain.",
                _ => $"Assalam-o-Alaikum! GDC Madyan Swat Admission Portal par khush-amdeed. Aap admission criteria, programs aur application status pooch sakte hain."
            },
            _ => role switch
            {
                Roles.Student => $"Hello{name}! I am your GDC Madyan Academic Assistant. How can I help with your courses, attendance, GPA/results, or fee status today?",
                Roles.Teacher => $"Welcome{name}! Faculty AI Assistant is ready to help you review teaching schedules, analyze student attendance, and track marks.",
                Roles.HOD => $"Greetings HOD{name}! I am here to assist you with departmental strength, faculty workload distribution, and student metrics.",
                Roles.Admin => $"Welcome Administrator{name}! College Management AI is ready to provide live analytics, admission stats, and operational drafting.",
                _ => $"Welcome to Government Degree College Madyan, Swat! How can I assist you with admissions, academic programs, or tracking your application?"
            }
        };
    }
}
