using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MobileI2VConsole.Models;
using MobileI2VConsole.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;

namespace MobileI2VConsole.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly IMediaPickerService _mediaPicker;
    private readonly IFileService _fileService;
    private readonly IModelManager _modelManager;

    [ObservableProperty]
    private string? selectedImagePath;

    [ObservableProperty]
    private string? promptText;

    [ObservableProperty]
    private ImageSource? imagePreview;

    [ObservableProperty]
    private bool isModelDownloaded;

    [ObservableProperty]
    private bool isDownloading;

    [ObservableProperty]
    private double downloadProgress;

    [ObservableProperty]
    private string downloadStatusText = "Models need to be downloaded";

    public ObservableCollection<PromptTemplate> PromptTemplates { get; } = new();

    public bool IsDownloadNeeded => !IsModelDownloaded;

    partial void OnIsModelDownloadedChanged(bool value)
        => OnPropertyChanged(nameof(IsDownloadNeeded));

    public HomeViewModel(
        IMediaPickerService mediaPicker,
        IFileService fileService,
        IModelManager modelManager)
    {
        _mediaPicker = mediaPicker;
        _fileService = fileService;
        _modelManager = modelManager;

        // Do not block the UI thread while reading packaged resources.
        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        await LoadPromptTemplatesAsync();
        await CheckAndExtractModelsAsync();
    }

    private async Task LoadPromptTemplatesAsync()
    {
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync("PromptTemplates.json");
            using var reader = new StreamReader(stream);
            var json = await reader.ReadToEndAsync();
            var templates = JsonSerializer.Deserialize<List<PromptTemplate>>(json);

            if (templates != null && templates.Count > 0)
            {
                PromptTemplates.Clear();
                foreach (var template in templates)
                    PromptTemplates.Add(template);
            }

            if (PromptTemplates.Count == 0)
                AddFallbackPromptTemplates();
        }
        catch
        {
            // The JSON resource may be absent from the package; keep the app usable.
            AddFallbackPromptTemplates();
        }
    }

    private void AddFallbackPromptTemplates()
    {
        if (PromptTemplates.Count > 0)
            return;

        PromptTemplates.Add(new PromptTemplate
        {
            Name = "Gentle Motion",
            Prompt = "gentle motion, smooth and subtle movement",
            Icon = "🌊"
        });

        PromptTemplates.Add(new PromptTemplate
        {
            Name = "Cinematic Pan",
            Prompt = "cinematic panning shot, slow camera movement",
            Icon = "🎬"
        });
    }

    partial void OnSelectedImagePathChanged(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value) && File.Exists(value))
            ImagePreview = ImageSource.FromFile(value);
        else
            ImagePreview = null;
    }

    [RelayCommand]
    private async Task PickImageAsync()
    {
        var result = await _mediaPicker.PickImageAsync();
        if (result != null)
            SelectedImagePath = result.FullPath;
    }

    [RelayCommand]
    private async Task CaptureImageAsync()
    {
        var result = await _mediaPicker.CaptureImageAsync();
        if (result != null)
            SelectedImagePath = result.FullPath;
    }

    [RelayCommand]
    private void ApplyTemplate(PromptTemplate template)
    {
        if (template != null)
            PromptText = template.Prompt;
    }

    [RelayCommand]
    private async Task DownloadModelsAsync()
    {
        if (IsDownloading)
            return;

        IsDownloading = true;
        DownloadProgress = 0;
        DownloadStatusText = "Downloading AI models...";

        try
        {
            var progress = new Progress<ModelStatus>(status =>
            {
                DownloadProgress = status.DownloadProgress;
                DownloadStatusText = $"Downloading {status.ModelName}... {status.DownloadProgress:P0}";
            });

            // Perform the real model download; do not report success without downloading.
            var success = await _modelManager.DownloadModelsAsync(progress);
            var statuses = _modelManager.GetAllStatus();
            IsModelDownloaded = success && statuses.Any() && statuses.All(status => status.IsDownloaded);

            DownloadStatusText = IsModelDownloaded
                ? "All models ready"
                : "Some models are still missing. Please try downloading again.";
        }
        catch (Exception ex)
        {
            IsModelDownloaded = false;
            DownloadStatusText = $"Download failed: {ex.Message}";
        }
        finally
        {
            IsDownloading = false;
        }
    }

    [RelayCommand]
    private async Task GenerateAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedImagePath) || !File.Exists(SelectedImagePath))
        {
            await Shell.Current.DisplayAlert("No Image", "Please select an image first.", "OK");
            return;
        }

        if (!IsModelDownloaded)
        {
            await Shell.Current.DisplayAlert(
                "Models Not Ready",
                "Please download the AI models first.",
                "OK");
            return;
        }

        var request = new GenerationRequest
        {
            ImagePath = SelectedImagePath,
            Prompt = PromptText,
            Width = 1280,
            Height = 720,
            // The base project currently produces 17 frames. Ten-second output
            // needs a separate generation/pipeline change and is not enabled here.
            FrameCount = 17,
            Fps = 17,
            DiffusionSteps = 2
        };

        var serialized = JsonSerializer.Serialize(request);
        await Shell.Current.GoToAsync("generation", new Dictionary<string, object>
        {
            ["Request"] = serialized
        });
    }

    [RelayCommand]
    private async Task CheckModelStatusAsync()
    {
        await CheckAndExtractModelsAsync();
    }

    private Task CheckAndExtractModelsAsync()
    {
        try
        {
            // Check status only at startup. Large model downloads happen only
            // when the user explicitly presses the Download Models command.
            var statuses = _modelManager.GetAllStatus();
            IsModelDownloaded = statuses.Any() && statuses.All(status => status.IsDownloaded);
            DownloadStatusText = IsModelDownloaded
                ? "All models ready"
                : "Models need to be downloaded";
        }
        catch
        {
            IsModelDownloaded = false;
            DownloadStatusText = "Models need to be downloaded";
        }

        return Task.CompletedTask;
    }
}
