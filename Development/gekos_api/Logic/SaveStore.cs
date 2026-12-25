using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace gekos_api.Logic
{
    public class ProfileSave
    {
        public int prestigeLevel;
        public int registrationDate;
        //Whether Athletics was split from Strength when this was saved
        public bool athletics;
        public Dictionary<string, float> skills = new Dictionary<string, float>();

        //Allocations don't survive a prestige or a profile wipe
        public bool BelongsTo(int currentPrestige, int currentRegistrationDate)
        {
            return prestigeLevel == currentPrestige && registrationDate == currentRegistrationDate;
        }

        //Points were spent on what Strength did at the time, so they are given back once if that changes.
        //The ones on Athletics have to be given back when it goes away, there would be no icon to do it from
        public bool SwitchAthletics(bool enabled, string strengthId, string athleticsId)
        {
            if (athletics == enabled) return false;
            athletics = enabled;
            return skills.Remove(enabled ? strengthId : athleticsId);
        }
    }

    //The save file is laid out as { save version: { profile ID: ProfileSave } }
    public class SaveStore
    {
        //Bump this whenever the way saves are handled changes in a breaking way. Every older save gets invalidated
        public const string SaveVersion = "2.0";

        private static readonly JsonSerializerOptions options = new JsonSerializerOptions
        {
            IncludeFields = true,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };
        //The file could have been edited by hand
        private static readonly JsonDocumentOptions lenient = new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip,
            //Otherwise they would throw much later, when the entry gets read
            AllowDuplicateProperties = false
        };

        private readonly string path;
        private readonly Action<string> log;

        public SaveStore(string path, Action<string> log)
        {
            this.path = path;
            this.log = log;
        }

        private string BackupPath => path + ".bak";

        public ProfileSave Load(string profileId)
        {
            JsonObject root = ReadRoot();
            JsonNode entry = (root[SaveVersion] as JsonObject)?[profileId];
            if (entry == null) return null;

            try
            {
                ProfileSave save = entry.Deserialize<ProfileSave>(options);
                if (save != null && save.skills == null) save.skills = new Dictionary<string, float>();
                return save;
            }
            catch (JsonException e)
            {
                Preserve(path, "damaged");
                log($"Could not read the saved skill points of this profile, starting over. A copy of the file was kept. {e.Message}");
                return null;
            }
        }

        public void Save(string profileId, ProfileSave save)
        {
            JsonObject root = ReadRoot();
            if (!(root[SaveVersion] is JsonObject profiles))
            {
                profiles = new JsonObject();
                root[SaveVersion] = profiles;
            }
            profiles[profileId] = JsonSerializer.SerializeToNode(save, options);
            Write(root);
        }

        //Reads the file, dropping whatever was written with an older save version
        private JsonObject ReadRoot()
        {
            if (!File.Exists(path) && !File.Exists(BackupPath)) return new JsonObject();

            JsonObject root = TryParse(path);
            if (root == null)
            {
                if (File.Exists(path)) Preserve(path, "damaged");
                root = TryParse(BackupPath);
                log(root != null
                    ? "The skill points save file was missing or damaged, restored it from its backup"
                    : "The skill points save file is damaged and has no usable backup, starting over");
                root = root ?? new JsonObject();
                Write(root);
            }

            List<string> outdated = root.Select(p => p.Key).Where(IsOutdated).ToList();
            if (outdated.Count > 0)
            {
                Preserve(path, $"pre-{SaveVersion}");
                foreach (string key in outdated) root.Remove(key);
                Write(root);
                log($"Skill points saved by an older version were reset, natural skill levels aren't affected. A copy of the old save was kept next to it");
            }

            return root;
        }

        private static bool IsOutdated(string key)
        {
            //Saves made before versioning existed are keyed by account ID, which doesn't parse as a version
            return !Version.TryParse(key, out Version version) || version < new Version(SaveVersion);
        }

        private static JsonObject TryParse(string file)
        {
            try
            {
                return File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file), null, lenient) as JsonObject : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        //Keeps a copy of a file without ever overwriting an earlier one
        private static void Preserve(string file, string tag)
        {
            if (!File.Exists(file)) return;
            string copy = $"{file}.{tag}";
            for (int i = 2; File.Exists(copy); i++) copy = $"{file}.{tag}-{i}";
            File.Copy(file, copy);
        }

        //Writes to a temporary file first, so that an interrupted write can't damage the save
        private void Write(JsonObject root)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, root.ToJsonString(options));

            if (File.Exists(path))
            {
                if (TryParse(path) != null) File.Copy(path, BackupPath, true);
                File.Delete(path);
            }
            File.Move(temp, path);
        }
    }
}
