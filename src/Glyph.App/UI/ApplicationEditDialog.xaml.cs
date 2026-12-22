using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using ArrowDeck.Applications;
using ArrowDeck.Core;
using ArrowDeck.Core.Applications;
using ArrowDeck.Localization;
using Glyph.Core.Logging;

using Button = System.Windows.Controls.Button;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using Color = System.Windows.Media.Color;
using MessageBox = System.Windows.MessageBox;
using TextBox = System.Windows.Controls.TextBox;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ArrowDeck.UI;

public sealed record EditSeqItem(Direction Direction, Thickness Margin);

/// <summary>
/// Add/Edit application dialog with arrow-icon sequence editor, real-time prefix/duplicate conflict blocking,
/// auto sequence assignment, icon preview & custom icon import to user store.
/// </summary>
public partial class ApplicationEditDialog : Wpf.Ui.Controls.FluentWindow
{
    private readonly ApplicationRepository _repo;
    private readonly ApplicationEntry _original;
    private readonly bool _isNew;
    private readonly List<Direction> _editSequence = new();
    private string? _customIconPath;
    private string? _pendingCustomSourceFile;
    private readonly ShellIconProvider _iconProvider;

    public string SavedEntryName { get; private set; } = string.Empty;

    public ApplicationEditDialog(ApplicationRepository repo, ApplicationEntry? existing, ApplicationEntry? initialDraft = null)
    {
        InitializeComponent();
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
        _isNew = existing is null;
        _original = existing?.Clone() ?? initialDraft?.Clone() ?? new ApplicationEntry
        {
            Id = Guid.NewGuid(),
            Enabled = true
        };
        _customIconPath = _original.IconPath;
        _iconProvider = new ShellIconProvider(_repo.IconsDirectory);

        Title = Localizer.Instance.Get(_isNew ? "AddAppDialogTitle" : "EditAppDialogTitle");
        NameBox.Text = _original.Name;
        TargetPathBox.Text = _original.TargetPath;
        ArgsBox.Text = _original.Arguments ?? string.Empty;
        WorkingDirBox.Text = _original.WorkingDirectory ?? string.Empty;
        EnabledCheck.IsChecked = _original.Enabled;

        if (_original.Sequence is { Count: > 0 })
        {
            _editSequence.AddRange(_original.Sequence);
        }
        else if (_isNew)
        {
            // Pre-fill with an auto sequence when adding a brand-new entry with no sequence yet.
            if (SequenceGenerator.TryGenerate(_repo.GetApplications(), null, out var autoSeq) && autoSeq is not null)
            {
                _editSequence.AddRange(autoSeq);
            }
        }

        RefreshSequencePreview();
        RefreshIconPreview();
    }

    private void RefreshSequencePreview()
    {
        var items = new List<EditSeqItem>();
        for (int i = 0; i < _editSequence.Count; i++)
        {
            items.Add(new EditSeqItem(_editSequence[i], new Thickness(0, 0, i < _editSequence.Count - 1 ? 6 : 0, 0)));
        }
        EditSequenceItems.ItemsSource = items;
        EmptySeqHint.Visibility = _editSequence.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateValidation();
    }

    private void RefreshIconPreview()
    {
        try
        {
            if (!string.IsNullOrEmpty(_pendingCustomSourceFile) && File.Exists(_pendingCustomSourceFile))
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(_pendingCustomSourceFile, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                IconPreview.Source = bmp;
            }
            else
            {
                IconPreview.Source = _iconProvider.GetIcon(_customIconPath, TargetPathBox.Text.Trim());
            }

            IconPathBox.Text = string.IsNullOrEmpty(_customIconPath) && string.IsNullOrEmpty(_pendingCustomSourceFile)
                ? Localizer.Instance.Get("DefaultIconLabel")
                : (_pendingCustomSourceFile ?? _customIconPath)!;
        }
        catch
        {
            IconPreview.Source = ShellIconProvider.GetPlaceholderIcon();
        }
    }

    private void Field_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded) return;
        RefreshIconPreview();
        UpdateValidation();
    }

    private void Field_ChangedState(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        UpdateValidation();
    }

    /// <summary>
    /// Real-time validation. Disables OK button on length error, blocking sequence conflict, or empty name/target.
    /// </summary>
    public bool UpdateValidation()
    {
        PathValidationText.Text = string.Empty;
        var okByFields = true;

        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            SequenceValidationText.Text = Localizer.Instance.Get("ErrNameRequired");
            SequenceValidationText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7B, 0x7B));
            OkButton.IsEnabled = false;
            return false;
        }

        bool enabled = EnabledCheck.IsChecked == true;
        var check = SequenceValidator.ValidateForSave(_editSequence, _repo.GetApplications(), excludingId: _original.Id, isCandidateEnabled: enabled);

        if (!check.IsValid && check.Error != SequenceValidationError.Conflict)
        {
            SequenceValidationText.Text = Localizer.Instance.Format("ErrSequenceLength", check.MinLength, check.MaxLength, _editSequence.Count);
            SequenceValidationText.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x40));
            okByFields = false;
        }
        else if (!check.IsValid && check.Error == SequenceValidationError.Conflict)
        {
            var names = string.Join("、", check.Conflicts.Select(c => c.ConflictingEntry.Name).Distinct());
            SequenceValidationText.Text = Localizer.Instance.Format("ErrSequenceConflict", names);
            SequenceValidationText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x6B));
            okByFields = false;
        }
        else if (check.DisabledOverlaps.Count > 0)
        {
            var names = string.Join("、", check.DisabledOverlaps.Select(d => d.Name).Distinct());
            SequenceValidationText.Text = enabled
                ? Localizer.Instance.Format("WarnDisabledSequenceOverlap", names)
                : names;
            SequenceValidationText.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x40));
        }
        else
        {
            SequenceValidationText.Text = Localizer.Instance.Get("SequenceValidText");
            SequenceValidationText.Foreground = new SolidColorBrush(Color.FromRgb(0x7D, 0xD8, 0x7A));
        }

        OkButton.IsEnabled = okByFields;
        return okByFields;
    }

    private void SequenceCaptureBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        SequenceCaptureBorder.Focus();
        e.Handled = true;
    }

    private void SequenceCaptureBorder_GotFocus(object sender, RoutedEventArgs e)
    {
        SequenceCaptureBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0xE8, 0xB8, 0x40));
    }

    private void SequenceCaptureBorder_LostFocus(object sender, RoutedEventArgs e)
    {
        SequenceCaptureBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x46, 0x53, 0x63));
    }

    private void SequenceCaptureBorder_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Never allow raw characters (including W/A/S/D letters) into the sequence box.
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var vk = KeyInterop.VirtualKeyFromKey(key);

        if (key == Key.Escape)
        {
            Keyboard.ClearFocus();
            return;
        }

        if (key == Key.Back)
        {
            RemoveLastDirectionInEditor();
            return;
        }

        if (DirectionKeyMap.TryFromVirtualKey(vk, out var dir) && _editSequence.Count < SequenceValidator.MaxLength)
        {
            _editSequence.Add(dir);
            RefreshSequencePreview();
        }
    }

    private void AddDir_Click(object sender, RoutedEventArgs e)
    {
        if (sender is ButtonBase btn && Enum.TryParse<Direction>(btn.Tag?.ToString(), out var dir))
        {
            if (_editSequence.Count < SequenceValidator.MaxLength)
            {
                _editSequence.Add(dir);
                RefreshSequencePreview();
            }
        }
    }

    public IReadOnlyList<Direction> EditorSequence => _editSequence.ToArray();
    public Button OkButtonControl => OkButton;

    public void AutoAssignSequenceInEditor()
    {
        if (SequenceGenerator.TryGenerate(_repo.GetApplications(), _original.Id, out var seq) && seq is not null)
        {
            _editSequence.Clear();
            _editSequence.AddRange(seq);
            RefreshSequencePreview();
        }
    }

    public void RemoveLastDirectionInEditor()
    {
        if (_editSequence.Count > 0) _editSequence.RemoveAt(_editSequence.Count - 1);
        RefreshSequencePreview();
    }

    private void AutoSequence_Click(object sender, RoutedEventArgs e) => AutoAssignSequenceInEditor();

    private void UndoSequence_Click(object sender, RoutedEventArgs e) => RemoveLastDirectionInEditor();

    private void ClearSequence_Click(object sender, RoutedEventArgs e)
    {
        _editSequence.Clear();
        RefreshSequencePreview();
    }

    private void BrowseTarget_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = Localizer.Instance.Get("OpenExeDialogTitle"),
            Filter = Localizer.Instance.Get("ExeFileFilter") + "|" + Localizer.Instance.Get("LnkFileFilter"),
            CheckFileExists = true,
            Multiselect = false
        };
        if (dlg.ShowDialog(this) == true)
        {
            TargetPathBox.Text = dlg.FileName;
            if (string.IsNullOrWhiteSpace(NameBox.Text))
            {
                NameBox.Text = Path.GetFileNameWithoutExtension(dlg.FileName);
            }
            if (string.IsNullOrWhiteSpace(WorkingDirBox.Text))
            {
                WorkingDirBox.Text = Path.GetDirectoryName(dlg.FileName);
            }
            RefreshIconPreview();
            UpdateValidation();
        }
    }

    private void BrowseWorkingDir_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            SelectedPath = Directory.Exists(WorkingDirBox.Text) ? WorkingDirBox.Text : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            WorkingDirBox.Text = dlg.SelectedPath;
        }
    }

    private void BrowseIcon_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = Localizer.Instance.Get("CustomIconDialogTitle"),
            Filter = Localizer.Instance.Get("IconFileFilter"),
            CheckFileExists = true,
            Multiselect = false
        };
        if (dlg.ShowDialog(this) == true)
        {
            _pendingCustomSourceFile = dlg.FileName;
            RefreshIconPreview();
        }
    }

    private void ResetIcon_Click(object sender, RoutedEventArgs e)
    {
        _pendingCustomSourceFile = null;
        _customIconPath = null;
        RefreshIconPreview();
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        if (!UpdateValidation()) return;

        var rawTarget = TargetPathBox.Text.Trim().Trim('"');
        var expandedTarget = Environment.ExpandEnvironmentVariables(rawTarget);
        bool isUri = expandedTarget.Contains("://", StringComparison.Ordinal) ||
                     (expandedTarget.IndexOf(':') > 1 && !Path.IsPathRooted(expandedTarget));

        if (string.IsNullOrWhiteSpace(expandedTarget) || (!isUri && !File.Exists(expandedTarget)))
        {
            PathValidationText.Text = string.IsNullOrWhiteSpace(expandedTarget)
                ? Localizer.Instance.Get("ErrTargetPathRequired")
                : Localizer.Instance.Format("ErrTargetPathNotFound", expandedTarget);
            return;
        }

        var resultEntry = new ApplicationEntry
        {
            Id = _original.Id,
            Name = NameBox.Text.Trim(),
            TargetPath = expandedTarget,
            Arguments = string.IsNullOrWhiteSpace(ArgsBox.Text) ? null : ArgsBox.Text,
            WorkingDirectory = string.IsNullOrWhiteSpace(WorkingDirBox.Text) ? null : WorkingDirBox.Text.Trim(),
            IconPath = _customIconPath,
            Sequence = _editSequence.ToList(),
            Enabled = EnabledCheck.IsChecked == true,
            SortOrder = _original.SortOrder
        };

        try
        {
            if (!string.IsNullOrEmpty(_pendingCustomSourceFile))
            {
                resultEntry.IconPath = ShellIconProvider.CopyCustomIconToUserStore(_pendingCustomSourceFile, _repo.IconsDirectory, resultEntry.Id);
            }
        }
        catch (Exception ex)
        {
            Logger.Error("Custom icon import failed", ex);
            PathValidationText.Text = ex.Message;
            return;
        }

        ConfigOperationResult res;
        if (_isNew)
        {
            res = _repo.AddApplication(resultEntry, out _, autoAssignSequence: false);
        }
        else
        {
            res = _repo.UpdateApplication(resultEntry);
        }

        if (!res.Success)
        {
            PathValidationText.Text = FormatRepoError(res);
            UpdateValidation();
            return;
        }

        DialogResult = true;
        SavedEntryName = resultEntry.Name;
        Close();
    }

    public static string FormatRepoError(ConfigOperationResult res)
    {
        return res.ErrorCode switch
        {
            ConfigErrorCode.NameRequired => Localizer.Instance.Get("ErrNameRequired"),
            ConfigErrorCode.TargetPathRequired => Localizer.Instance.Get("ErrTargetPathRequired"),
            ConfigErrorCode.SequenceInvalidLength => Localizer.Instance.Format("ErrSequenceLength", SequenceValidator.MinLength, SequenceValidator.MaxLength, 0),
            ConfigErrorCode.SequenceConflict => Localizer.Instance.Format("ErrSequenceConflict", string.Join("、", res.Details)),
            ConfigErrorCode.NotFound => Localizer.Instance.Get("ErrNotFound"),
            _ => Localizer.Instance.Get("SaveFailedMessage")
        };
    }
}
