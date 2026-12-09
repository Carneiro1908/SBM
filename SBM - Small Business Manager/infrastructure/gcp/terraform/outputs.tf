output "instance_name" {
  description = "The name of the GCE instance."
  value       = google_compute_instance.sbm.name
}

output "instance_public_ip" {
  description = "Reserved external public IP address assigned to the SBM instance."
  value       = google_compute_address.sbm_ip.address
}

output "instance_private_ip" {
  description = "Private IP address of the instance inside sbm-vpc."
  value       = google_compute_instance.sbm.network_interface[0].network_ip
}

output "grocery_instance_name" {
  description = "Dedicated Compute Engine server for grocery and fruit businesses."
  value       = google_compute_instance.grocery.name
}

output "grocery_instance_private_ip" {
  description = "Private IP used by the main application VM to reach the grocery API."
  value       = google_compute_instance.grocery.network_interface[0].network_ip
}

output "site_instance_name" {
  description = "Dedicated VM serving the public SBM marketing site."
  value       = google_compute_instance.site.name
}

output "site_public_ip" {
  description = "Reserved external IPv4 address for the public marketing site."
  value       = google_compute_address.site_ip.address
}

output "ssh_command" {
  description = "Command to SSH into the instance using gcloud CLI."
  value       = "gcloud compute ssh ${google_compute_instance.sbm.name} --zone=${var.zone} --project=${var.project_id}"
}
