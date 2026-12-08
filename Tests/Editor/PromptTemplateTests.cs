using System.Collections.Generic;
using NUnit.Framework;

namespace GrokImagine.Tests
{
    public sealed class PromptTemplateTests
    {
        [Test]
        public void ExtractsUniqueKeysInOrder()
        {
            var keys = PromptTemplate.ExtractKeys("A {style} of {subject} in {style}");

            Assert.That(keys, Is.EqualTo(new[] { "style", "subject" }));
        }

        [Test]
        public void IgnoresBracesThatAreNotIdentifiers()
        {
            var keys = PromptTemplate.ExtractKeys("Keep {card-name} and {1bad} but use {ok_name} and {}");

            Assert.That(keys, Is.EqualTo(new[] { "ok_name" }));
        }

        [Test]
        public void SyncKeepsValuesAndDropsRemovedKeys()
        {
            var existing = new List<PromptField>
            {
                new PromptField { key = "style", value = "flat" },
                new PromptField { key = "old", value = "gone" },
            };

            var synced = PromptTemplate.Sync("A {subject} drawn in {style}", existing);

            Assert.That(synced.Count, Is.EqualTo(2));
            Assert.That(synced[0].key, Is.EqualTo("subject"));
            Assert.That(synced[0].value, Is.EqualTo(""));
            Assert.That(synced[1].key, Is.EqualTo("style"));
            Assert.That(synced[1].value, Is.EqualTo("flat"));
        }

        [Test]
        public void RenderReplacesEveryOccurrenceAndLeavesUnknownTokens()
        {
            var fields = new List<PromptField>
            {
                new PromptField { key = "style", value = "stencil" },
            };

            var rendered = PromptTemplate.Render("A {style} and {style} {unknown}", fields);

            Assert.That(rendered, Is.EqualTo("A stencil and stencil {unknown}"));
        }

        [Test]
        public void RenderTreatsNullPromptAsEmpty()
        {
            Assert.That(PromptTemplate.Render(null, null), Is.EqualTo(""));
        }
    }
}
