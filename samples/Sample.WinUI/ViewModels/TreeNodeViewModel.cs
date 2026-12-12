using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Collections;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Mvvm.ViewModels;
using Microsoft.Extensions.Logging;
using Sample.Enumerations;
using Sample.Models;
using System.Collections.ObjectModel;

namespace Sample.ViewModels;

public partial class TreeNodeViewModel : ViewModelNavigation<TreeNode<Guid, PublicationItem>>
{
    /// <summary>
    /// Gets the title.
    /// </summary>
    /// <value>The title.</value>
    public override string Title { get { return _commonServices.LanguageService.GetString("TreeNode"); } }

    /// <summary>
    /// Gets or sets the Publication property value.
    /// </summary>
    public ObservableCollection<TreeNode<Guid, PublicationItem>> Publication
    {
        get => GetValue<ObservableCollection<TreeNode<Guid, PublicationItem>>>();
        set => SetValue(value);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InfoViewModel"/> class.
    /// </summary>
    /// <param name="commonServices">The common services.</param>
    /// <param name="logger"></param>
    public TreeNodeViewModel(ICommonServices commonServices, ILogger<TreeNodeViewModel> logger)
        : base(commonServices, logger)
    {
        Publication = [];

        var publicationId = Guid.NewGuid();
        PublicationNode publication = new(new PublicationItem(publicationId, "Test publication", PublicationItemTypes.Chapter));

        PublicationItem chapter1Model = new(publicationId, "Chapter 1", PublicationItemTypes.Chapter);
        PublicationItem topicAModel = new(publicationId, "Topic A", PublicationItemTypes.Topic);
        PublicationItem documentA1Model = new(publicationId, "Document A1", PublicationItemTypes.Document);
        PublicationItem documentA2Model = new(publicationId, "Document A2", PublicationItemTypes.Document);
        PublicationItem documentA3Model = new(publicationId, "Document A3", PublicationItemTypes.Document);
        PublicationItem topicBModel = new(publicationId, "Topic B", PublicationItemTypes.Topic);
        PublicationItem documentB1Model = new(publicationId, "Document B1", PublicationItemTypes.Document);
        PublicationItem documentB2Model = new(publicationId, "Document B2", PublicationItemTypes.Document);
        PublicationItem documentB3Model = new(publicationId, "Document B3", PublicationItemTypes.Document);
        PublicationItem documentB4Model = new(publicationId, "Document B4", PublicationItemTypes.Document);
        PublicationItem chapter2Model = new(publicationId, "Chapter 2", PublicationItemTypes.Chapter);
        PublicationItem topicCModel = new(publicationId, "Topic C", PublicationItemTypes.Topic);
        PublicationItem documentC1Model = new(publicationId, "Document C1", PublicationItemTypes.Document);
        PublicationItem documentC2Model = new(publicationId, "Document C2", PublicationItemTypes.Document);
        PublicationItem documentC3Model = new(publicationId, "Document C3", PublicationItemTypes.Document);
        PublicationItem documentC4Model = new(publicationId, "Document C4", PublicationItemTypes.Document);
        PublicationItem documentC5Model = new(publicationId, "Document C5", PublicationItemTypes.Document);

        PublicationNode chapter1 = publication.Add(chapter1Model);
        PublicationNode topicA = chapter1.Add(topicAModel);
        topicA.Add(documentA1Model);
        topicA.Add(documentA2Model);
        topicA.Add(documentA3Model);

        PublicationNode topicB = chapter1.Add(topicBModel);
        topicB.Add(documentB1Model);
        topicB.Add(documentB2Model);
        topicB.Add(documentB3Model);
        topicB.Add(documentB4Model);

        PublicationNode chapter2 = publication.Add(chapter2Model);

        PublicationNode topicC = chapter2.Add(topicCModel);
        topicC.Add(documentC1Model);
        topicC.Add(documentC2Model);
        topicC.Add(documentC3Model);
        topicC.Add(documentC4Model);
        topicC.Add(documentC5Model);

        Publication.Add(publication);
    }
}
