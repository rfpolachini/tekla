using System.Reflection;

[assembly: AssemblyTitle("Tekla")]
[assembly: AssemblyDescription("Reescrita PT-BR profissional leve e traducao EN <-> PT com atalho global.")]
[assembly: AssemblyCompany("Rafael Polachini")]
[assembly: AssemblyProduct("Tekla")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Rafael Polachini")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]

namespace Tekla
{
    public static class AppInfo
    {
        public const string Name = "Tekla";
        public const string Version = "1.0.2";
        public const string DefaultGitHubRepo = "rfpolachini/tekla";
        public const string DefaultPrimaryModel = "gemini-3.8-flash";
        public const string DefaultFallbackModel = "gemini-3.5-flash-lite";
        public const string AiStudioUrl = "https://aistudio.google.com/apikey";

        public const string DefaultStyleProfile =
            "Tom profissional leve, claro e humano, ideal para WhatsApp de trabalho, Slack e e-mails objetivos. " +
            "Evite palavras burocraticas ou engessadas (como 'prezado', 'outrossim', 'venho por meio desta'). " +
            "Mantenha a naturalidade do portugues brasileiro contemporaneo.";
    }
}
