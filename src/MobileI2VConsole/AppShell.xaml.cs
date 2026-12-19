using Microsoft.Extensions.DependencyInjection;
using MobileI2VConsole.Views;

namespace MobileI2VConsole;

public partial class AppShell : Shell
{
    public AppShell(IServiceProvider services)
    {
        InitializeComponent();

        // Resolve HomePage through MAUI dependency injection because
        // HomePage requires HomeViewModel in its constructor.
        var homePage = services.GetRequiredService<HomePage>();

        var homeContent = new ShellContent
        {
            Title = "AI Dunia Ceria Anak",
            Route = "home",
            Content = homePage
        };

        var homeSection = new ShellSection
        {
            Title = "Home"
        };
        homeSection.Items.Add(homeContent);

        var rootItem = new ShellItem();
        rootItem.Items.Add(homeSection);
        Items.Add(rootItem);

        Routing.RegisterRoute("generation", typeof(GenerationPage));
        Routing.RegisterRoute("result", typeof(ResultPage));
    }
}
